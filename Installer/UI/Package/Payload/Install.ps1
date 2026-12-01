[CmdletBinding()]
param([switch]$Uninstall)
$ErrorActionPreference='Stop'
$principal=[Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if(!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) -or ![Environment]::Is64BitProcess){
    throw 'Run the native READ installer with elevated 64-bit Windows PowerShell.'
}
$package=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'NativeRead.json') -Raw|ConvertFrom-Json
if($package.Schema -ne 1 -or $package.ReadService -notin 'InterceptorReadClass','InterceptorKeyboardMouseReadClass' -or
    $package.LegacyService -notin 'Interceptor','InterceptorKeyboardMouse','InterceptorKeyboardMouseRelease'){
    throw 'Unexpected native READ package identity.'
}
$folder=Join-Path $PSScriptRoot 'Driver'
foreach($name in $package.Driver,$package.Inf,$package.Catalog){
    if(!$name -or [IO.Path]::GetFileName($name) -cne $name){throw 'Invalid package file name.'}
}
$helper=Join-Path $PSScriptRoot 'NativeReadSetup.exe'
$registration=Join-Path $PSScriptRoot 'Set-InterceptorReadFilter.ps1'
$pnputil=Join-Path $env:WINDIR 'System32\pnputil.exe'
$inf=Join-Path $folder $package.Inf
$lock=[Threading.Mutex]::new($false,'Global\InterceptorSetup-Maintenance')
$state='HKLM:\SOFTWARE\TitanCSA\NativeRead\'+$package.LegacyService
$owned=$false
try {
    try{$owned=$lock.WaitOne(30000)}catch [Threading.AbandonedMutexException]{$owned=$true}
    if(!$owned){throw 'A setup operation is already running.'}
    foreach($legacy in 'Interceptor','InterceptorKeyboardMouse','InterceptorKeyboardMouseRelease'){
        $legacyKey='HKLM:\SYSTEM\CurrentControlSet\Services\'+$legacy
        if(Test-Path -LiteralPath $legacyKey){
            throw "Finish uninstalling the previous input mapper ($legacy) and restart Windows before running this package."
        }
    }
    $current=Get-CimInstance Win32_SystemDriver -Filter ("Name='"+$package.ReadService+"'")
    $image=[Environment]::ExpandEnvironmentVariables([string]$current.PathName).Trim('"')
    if($image.StartsWith('\SystemRoot\',[StringComparison]::OrdinalIgnoreCase)){
        $image=Join-Path $env:SystemRoot $image.Substring('\SystemRoot\'.Length)
    }elseif($image.StartsWith('\??\',[StringComparison]::Ordinal)){
        $image=$image.Substring('\??\'.Length)
    }
    if($image){
        $ownerDirectory=[IO.Path]::GetFileName([IO.Path]::GetDirectoryName($image))
        if(!$ownerDirectory.StartsWith(($package.Inf+'_'),[StringComparison]::OrdinalIgnoreCase)){
            throw 'Another READ package owns the class filter service. Remove it before continuing.'
        }
        $installedInf=Join-Path ([IO.Path]::GetDirectoryName($image)) $package.Inf
        $installedDescription=Get-Content -LiteralPath $installedInf -Raw
        $installedVersion=[regex]::Match($installedDescription,'(?im)^DriverVer=[^,\r\n]+,([0-9.]+)\s*$')
        if(!$installedVersion.Success){throw 'The installed READ package has no readable version.'}
        $installedVersion=[version]$installedVersion.Groups[1].Value
        if($installedVersion -gt [version]$package.Version -or
            ($Uninstall -and $installedVersion -ne [version]$package.Version)){
            throw "Use the installer matching the installed READ version ($installedVersion)."
        }
    }
    if($Uninstall){
        $changes=@(& $registration -Service $package.ReadService -Disable -PassThru)
        & $helper --remove-control
        if($LASTEXITCODE -notin 0,3010){throw 'The root control endpoint could not be removed.'}
        $reboot=$LASTEXITCODE -eq 3010
        $running=Get-CimInstance Win32_SystemDriver -Filter ("Name='"+$package.ReadService+"'")
        if($changes.Count -or $reboot -or $running.State -eq 'Running'){
            Write-Host 'Restart Windows, then rerun with -Uninstall to remove the inactive package.'
            exit 3010
        }
        $packages=@(Get-WindowsDriver -Online|Where-Object {
            [IO.Path]::GetFileName($_.OriginalFileName) -ieq $package.Inf -and
            [Version]$_.Version -eq [Version]$package.Version
        })
        $expected=(Get-FileHash -LiteralPath $inf -Algorithm SHA256).Hash
        foreach($old in $packages){
            if($old.Driver -notmatch '^oem[0-9]+\.inf$'){throw 'Unexpected Driver Store name.'}
            if((Get-FileHash -LiteralPath $old.OriginalFileName -Algorithm SHA256).Hash -cne $expected){
                throw 'The Driver Store INF differs from the packaged native READ INF.'
            }
            & $pnputil /delete-driver $old.Driver
            if($LASTEXITCODE -notin 0,3010){throw 'Windows retained the inactive driver package.'}
            if($LASTEXITCODE -eq 3010){exit 3010}
        }
        Remove-ItemProperty -LiteralPath $state -Name PendingBoot -ErrorAction SilentlyContinue
        exit 0
    }

    $catalog=Get-AuthenticodeSignature -LiteralPath (Join-Path $folder $package.Catalog)
    $driver=Get-AuthenticodeSignature -LiteralPath (Join-Path $folder $package.Driver)
    if($catalog.Status -ne 'Valid' -or $driver.Status -ne 'Valid'){throw 'A valid catalog and driver signature are required.'}
    if($package.Laboratory){
        $model=Get-CimInstance Win32_ComputerSystem
        if($model.Manufacturer -ne 'Microsoft Corporation' -or $model.Model -ne 'Virtual Machine' -or
           $catalog.SignerCertificate.Thumbprint -ne $package.Certificate -or
           $driver.SignerCertificate.Thumbprint -ne $package.Certificate){
            throw 'A test-signed package requires its verified certificate and a dedicated Hyper-V guest.'
        }
    }elseif($catalog.SignerCertificate.Subject -notlike 'CN=Microsoft Windows Hardware Compatibility Publisher,*' -or
        $driver.SignerCertificate.Subject -notlike 'CN=Microsoft Windows Hardware Compatibility Publisher,*'){
        throw 'Import the Microsoft-signed return before installing on a customer computer.'
    }

    $description=Get-Content -LiteralPath $inf -Raw
    if($description -match '(?i)HID\\' -or $description -notmatch ('(?im)^AddService='+[regex]::Escape($package.ReadService)+',2,ReadService\r?$')){
        throw 'The INF must install only the class filter on the root control endpoint.'
    }
    $valid=& $registration -Service $package.ReadService -CheckOnly -RequireRegistered -PassThru
    $boot=(Get-CimInstance Win32_OperatingSystem).LastBootUpTime.ToUniversalTime().Ticks.ToString()
    $pending=(Get-ItemProperty -LiteralPath $state -Name PendingBoot -ErrorAction SilentlyContinue).PendingBoot
    $sameImage=$image -and $installedVersion -eq [version]$package.Version -and (Test-Path -LiteralPath $image) -and
        (Get-FileHash -LiteralPath $image).Hash -eq (Get-FileHash -LiteralPath (Join-Path $folder $package.Driver)).Hash
    if($valid -and $sameImage -and $pending -eq $boot){
        Write-Host 'Restart Windows to load the class filter.'
        exit 3010
    }
    if($valid -and $sameImage){
        & $helper --status
        if($LASTEXITCODE -eq 0){
            Remove-ItemProperty -LiteralPath $state -Name PendingBoot -ErrorAction SilentlyContinue
            exit 0
        }
    }
    & $pnputil /add-driver $inf
    if($LASTEXITCODE -notin 0,3010){throw 'Windows rejected the control package.'}
    # The service path can point to the replacement image before Windows reloads the kernel driver.
    if(!(Test-Path -LiteralPath $state)){New-Item -Path $state -Force|Out-Null}
    New-ItemProperty -LiteralPath $state -Name PendingBoot -Value $boot -PropertyType String -Force|Out-Null
    & $helper --install-control $inf
    if($LASTEXITCODE -notin 0,3010){throw 'Windows could not configure the root READ endpoint.'}
    & $registration -Service $package.ReadService
    Write-Host 'Restart Windows to load the class filter.'
    exit 3010
}finally{
    if($owned){$lock.ReleaseMutex()}
    $lock.Dispose()
}
