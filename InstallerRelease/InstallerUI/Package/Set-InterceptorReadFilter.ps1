[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)]
    [ValidateSet('InterceptorReadClass','InterceptorKeyboardMouseReadClass')]
    [string]$Service,
    [switch]$Disable,
    [string[]]$OnlyClass,
    [object[]]$Restore,
    [switch]$PassThru,
    [switch]$IncludeSnapshot
)

$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsIdentity]::GetCurrent()
$principal=[Security.Principal.WindowsPrincipal]::new($identity)
if(!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    throw 'Run this command as an administrator after installing the signed Control driver package.'
}

if($Restore -and ($Disable -or $OnlyClass)){throw 'Use rollback without another filter operation.'}
if(!$Disable -and !$Restore){
    $serviceKey="HKLM:\SYSTEM\CurrentControlSet\Services\$Service"
    $image=(Get-ItemProperty -LiteralPath $serviceKey -Name ImagePath).ImagePath
    if($image.StartsWith('\SystemRoot\',[StringComparison]::OrdinalIgnoreCase)){
        $image=Join-Path $env:SystemRoot $image.Substring('\SystemRoot\'.Length)
    } elseif($image.StartsWith('\??\',[StringComparison]::Ordinal)){
        $image=$image.Substring('\??\'.Length)
    }
    $image=[Environment]::ExpandEnvironmentVariables($image)
    if([IO.Path]::GetFileName($image) -ine ($Service+'.sys') -or ![IO.Path]::IsPathRooted($image) -or
        (Get-AuthenticodeSignature -LiteralPath $image).Status -ne 'Valid'){
        throw "The installed class filter does not have a valid signature: $Service"
    }
}
$classes=[ordered]@{
    '{4D36E96B-E325-11CE-BFC1-08002BE10318}'='kbdclass'
    '{4D36E96F-E325-11CE-BFC1-08002BE10318}'='mouclass'
}
function Get-InterceptorReadFilterOrder([string[]]$Current,[string]$ClassDriver,[string]$ReadService,[bool]$Remove) {
    if($ClassDriver -notin $Current){throw "Required Windows class driver missing: $ClassDriver"}
    $next=[string[]]@($Current | Where-Object {$_ -ine $ReadService})
    if(!$Remove){
        $other=@('InterceptorReadClass','InterceptorKeyboardMouseReadClass') | Where-Object {$_ -ine $ReadService}
        if($other -in $next){throw "Another READ filter is registered: $other"}
        # Repair a stale position or duplicate without reordering other filters.
        $next=[string[]]($next+@($ReadService))
    }
    return $next
}
$path='SYSTEM\CurrentControlSet\Control\Class\'
$changes=[Collections.Generic.List[object]]::new()
$written=[Collections.Generic.List[object]]::new()
$mutex=[Threading.Mutex]::new($false,'Global\InterceptorReadClassInstall')
if(!$mutex.WaitOne(10000)){
    $mutex.Dispose()
    throw 'Another READ filter installation is in progress.'
}
try {
    $rollback=@{}
    foreach($entry in $Restore){
        if(!$classes.Contains($entry.Key) -or $rollback.ContainsKey($entry.Key)){throw 'Invalid READ filter rollback entry.'}
        $rollback[$entry.Key]=$entry
    }
    foreach($id in $OnlyClass){if(!$classes.Contains($id)){throw "Unexpected class: $id"}}
    foreach($class in $classes.GetEnumerator()){
        if($OnlyClass -and $class.Key -notin $OnlyClass){continue}
        if($Restore -and !$rollback.ContainsKey($class.Key)){continue}
        $key=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($path+$class.Key,$true)
        if(!$key){throw "Class key unavailable: $($class.Key)"}
        try {
            $old=[string[]]$key.GetValue('UpperFilters',[string[]]@())
            if($Restore){
                $entry=$rollback[$class.Key]
                $next=[string[]]$entry.Before
                if(($old -join "`0") -ceq ($next -join "`0")){continue}
                if(($old -join "`0") -cne ($entry.After -join "`0")){throw 'The class filters changed after installation.'}
                if($class.Value -notin $next){throw 'The rollback snapshot is missing the class driver.'}
            }else{
                $next=[string[]]@(Get-InterceptorReadFilterOrder $old $class.Value $Service ([bool]$Disable))
            }
            if(($old -join "`0") -cne ($next -join "`0")){
                $changes.Add([pscustomobject]@{Key=$class.Key;Before=$old;After=$next})
            }
        } finally {$key.Dispose()}
    }
    if(!$changes.Count){Write-Host 'The requested filter state is already configured.';return}
    $operation=if($Restore){'Restore class filter order'}elseif($Disable){'Remove'}else{'Append above the Windows class drivers'}
    if(!$PSCmdlet.ShouldProcess($Service,$operation)){return}
    foreach($change in $changes){
        $key=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($path+$change.Key,$true)
        try {
            $current=[string[]]$key.GetValue('UpperFilters',[string[]]@())
            if(($current -join "`0") -cne ($change.Before -join "`0")){throw 'The class filters changed concurrently.'}
            $key.SetValue('UpperFilters',([string[]]$change.After),[Microsoft.Win32.RegistryValueKind]::MultiString)
            $written.Add($change)
        } finally {$key.Dispose()}
    }
} catch {
    foreach($change in $written){
        $key=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($path+$change.Key,$true)
        try {
            $current=[string[]]$key.GetValue('UpperFilters',[string[]]@())
            if(($current -join "`0") -ceq ($change.After -join "`0")){
                $key.SetValue('UpperFilters',([string[]]$change.Before),[Microsoft.Win32.RegistryValueKind]::MultiString)
            }
        } finally {$key.Dispose()}
    }
    throw
} finally {
    $mutex.ReleaseMutex()
    $mutex.Dispose()
}
Write-Host 'The new filters take effect after the device stacks restart.'

if($PassThru){if($IncludeSnapshot){$written}else{$written | ForEach-Object Key}}
