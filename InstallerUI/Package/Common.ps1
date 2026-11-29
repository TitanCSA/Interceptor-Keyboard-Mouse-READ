$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$script:InterceptorService='InterceptorKeyboardMouse'
$script:InterceptorReadService='InterceptorKeyboardMouseReadClass'
function Assert-Administrator {
    if(!([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Privileges administrateur requis.' }
    if(![Environment]::Is64BitProcess) { throw 'Utiliser Windows PowerShell x64.' }
    if([Environment]::OSVersion.Version.Build -lt 16299) { throw 'Windows 10 version 1709 ou plus recent, ou Windows 11 x64 requis.' }
}
function Assert-InterceptorInstallationBoundary {
    foreach($name in @('Interceptor','InterceptorKeyboardMouseRelease')){
        if(Test-Path -LiteralPath ('HKLM:\SYSTEM\CurrentControlSet\Services\'+$name)){
            $script:InterceptorLastExitCode=1638
            throw ('Incompatible Interceptor edition is still installed or pending removal: '+$name+'. Uninstall that edition and restart Windows before installing this product. Its driver and services were not changed.')
        }
    }
}
function Add-InterceptorPackage([string]$Path) {
    $result=Invoke-InterceptorProcess (Get-InterceptorWindowsTool 'pnputil.exe') @('/add-driver',$Path) -TimeoutMs 300000
    if($result.ExitCode -notin @(0,3010)){throw ('Driver Store add failed: '+$Path+'; exit '+$result.ExitCode)}
    $script:InterceptorNeedsReboot=$script:InterceptorNeedsReboot -or $result.ExitCode -eq 3010
}
function Remove-InterceptorPackage([string]$Name) {
    if($Name -notmatch '^oem[0-9]+\.inf$'){throw 'Invalid owned Driver Store package name.'}
    $result=Invoke-InterceptorProcess (Get-InterceptorWindowsTool 'pnputil.exe') @('/delete-driver',$Name,'/uninstall') -TimeoutMs 300000
    if($result.ExitCode -notin @(0,3010)){throw ('Driver Store remove failed: '+$Name+'; exit '+$result.ExitCode)}
    $script:InterceptorNeedsReboot=$script:InterceptorNeedsReboot -or $result.ExitCode -eq 3010
}
function Start-InterceptorLog([string]$Name) {
    $folder=Join-Path $env:ProgramData 'InterceptorKeyboardMouse'
    Initialize-InterceptorStorage
    $script:InterceptorOperationLabel=$Name
    $script:InterceptorLogPath=Join-Path $folder ($Name+'-'+(Get-Date -Format yyyyMMdd-HHmmss)+'-'+[Guid]::NewGuid().ToString('N')+'.log')
    Start-Transcript -Path $script:InterceptorLogPath|Out-Null
    Write-Host ('Setup log: '+$script:InterceptorLogPath)
}
function Get-InterceptorPackages {
    @(Get-WindowsDriver -Online | Where-Object {
        $_.ProviderName -eq 'TitanCSA Keyboard Mouse' -and
        [IO.Path]::GetFileName($_.OriginalFileName) -in @('interceptorkeyboardmousekeyboard.inf','interceptorkeyboardmousemouse.inf','interceptorkeyboardmousecontrol.inf')
    })
}
function Get-InterceptorSigningMode([string]$Payload) {
    $path=Join-Path $Payload 'Signing.json'
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw 'Package signing policy is missing.'}
    $policy=Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    if($policy.Schema -ne 1 -or $policy.Mode -notin @('Development','Microsoft')){throw 'Politique de signature du paquet invalide.'}
    return [string]$policy.Mode
}
function Assert-InterceptorPayload([string]$Payload,[switch]$AllowDevelopment) {
    $manifest=Get-Content -LiteralPath (Join-Path $Payload 'SHA256.json') -Raw | ConvertFrom-Json
    $mode=Get-InterceptorSigningMode $Payload
    $names=@('InterceptorKeyboardMouseReadClass.sys','InterceptorKeyboardMouse.sys','InterceptorKeyboardMouseKeyboard.inf','InterceptorKeyboardMouseMouse.inf','InterceptorKeyboardMouseControl.inf','interceptorkeyboardmousekeyboard.cat','interceptorkeyboardmousemouse.cat','interceptorkeyboardmousecontrol.cat','InterceptorExample.exe')
    if($mode -eq 'Development' -and !$AllowDevelopment){throw 'This product has a new driver identity. Microsoft signing is required before installation. Submit the product CAB and import its signed return; no Windows setting was changed.'}
    if(Test-Path -LiteralPath (Join-Path $Payload 'Signing.json')){$names+= 'Signing.json'}
    $policy=Get-Content -LiteralPath (Join-Path $Payload 'Signing.json') -Raw|ConvertFrom-Json
    if([version]$policy.DriverVersion -lt [version]'1.0.5.4'){throw 'This installer requires the keyboard and mouse mapper packages, version 1.0.5.4 or later.'}
    $clockRequired=@(Get-ChildItem -LiteralPath $Payload -Filter '*Control.inf'|Where-Object {[IO.File]::ReadAllText($_.FullName).Contains('TitanDemoClock.sys')}).Count -gt 0
    if(!$clockRequired -or !$policy.ClockRequired -or $policy.TrialSeconds -ne 3600){throw 'The one-hour demo requires its resident kernel clock.'}
    if($clockRequired){$names+='TitanDemoClock.sys'}
    foreach($name in $names) {
        $path=Join-Path $Payload $name
        if(!(Test-Path -LiteralPath $path -PathType Leaf) -or !$manifest.$name -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $manifest.$name){throw "Paquet incomplet ou modifie: $name"}
    }
    foreach($name in @('InterceptorKeyboardMouseKeyboard.inf','InterceptorKeyboardMouseMouse.inf','InterceptorKeyboardMouseControl.inf')){
        $inf=Get-Content -LiteralPath (Join-Path $Payload $name) -Raw
        if($inf -notmatch '(?im)^\s*AddService\s*=\s*InterceptorKeyboardMouse\s*,'){throw "Unexpected service identity: $name"}
        if($name -notlike '*Control.inf' -and $inf -notmatch '(?im)^\s*AddService\s*=\s*InterceptorKeyboardMouse\s*,\s*2\s*,'){throw "Input package must install Interceptor as the function driver: $name"}
    }
    $readControl=Get-Content -LiteralPath (Join-Path $Payload 'InterceptorKeyboardMouseControl.inf') -Raw
    if($readControl -notmatch '(?im)^\s*AddService\s*=\s*InterceptorKeyboardMouseReadClass\s*,\s*0\s*,'){throw 'Missing READ class filter service.'}
    if($mode -eq 'Microsoft') {
        $readSignature=Get-AuthenticodeSignature -LiteralPath (Join-Path $Payload 'InterceptorKeyboardMouseReadClass.sys')
        if($readSignature.Status -ne 'Valid' -or $readSignature.SignerCertificate.Subject -notlike 'CN=Microsoft Windows Hardware Compatibility Publisher,*'){throw 'Invalid READ class filter signature.'}
        if($clockRequired){$sig=Get-AuthenticodeSignature -LiteralPath (Join-Path $Payload 'TitanDemoClock.sys');if($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notlike 'CN=Microsoft Windows Hardware Compatibility Publisher,*'){throw 'Invalid resident clock signature.'}}

        foreach($name in @('InterceptorKeyboardMouse.sys','InterceptorKeyboardMouseKeyboard.cat','InterceptorKeyboardMouseMouse.cat','InterceptorKeyboardMouseControl.cat')) {
            $signature=Get-AuthenticodeSignature -LiteralPath (Join-Path $Payload $name)
            if($signature.Status -ne 'Valid' -or !$signature.SignerCertificate -or
               $signature.SignerCertificate.Subject -ne 'CN=Microsoft Windows Hardware Compatibility Publisher, O=Microsoft Corporation, L=Redmond, S=Washington, C=US') {
                throw "Signature Microsoft invalide: $name"
            }
        }
    }
    return $mode
}
function Set-InterceptorReadBinding([string]$Service,[switch]$Disable,[object[]]$Restore,[switch]$CheckOnly,[switch]$RequireRegistered) {
    & (Join-Path $PSScriptRoot 'Set-InterceptorReadFilter.ps1') -Service $Service -Disable:$Disable -Restore $Restore -CheckOnly:$CheckOnly -RequireRegistered:$RequireRegistered -PassThru -IncludeSnapshot
}
function Get-InterceptorInstalledDriverHash([string]$Service,[switch]$RequireRunning) {
    $driver=Get-CimInstance Win32_SystemDriver -Filter "Name='$Service'"
    if(!$driver -or ($RequireRunning -and $driver.State -ne 'Running')){return $null}
    $path=([string]$driver.PathName).Trim('"')
    if($path.StartsWith('\SystemRoot\',[StringComparison]::OrdinalIgnoreCase)){
        $path=Join-Path $env:WINDIR $path.Substring('\SystemRoot\'.Length)
    }elseif($path.StartsWith('\??\',[StringComparison]::Ordinal)){
        $path=$path.Substring('\??\'.Length)
    }
    $path=[Environment]::ExpandEnvironmentVariables($path)
    if([IO.Path]::IsPathRooted($path) -and [IO.Path]::GetFileName($path) -ieq ($Service+'.sys')){
        return (Get-FileHash -LiteralPath $path -Algorithm SHA256 -ErrorAction SilentlyContinue).Hash
    }
}
. (Join-Path $PSScriptRoot 'Lifecycle.ps1')

function Invoke-InterceptorSetupHelper([string]$Helper,[string[]]$Arguments,[int]$TimeoutMs=180000) {
    return [int](Invoke-InterceptorProcess $Helper $Arguments -TimeoutMs $TimeoutMs).ExitCode
}

. (Join-Path $PSScriptRoot 'Maintenance.ps1')
