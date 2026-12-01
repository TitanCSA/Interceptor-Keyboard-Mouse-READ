[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)]
    [ValidateSet('InterceptorReadClass','InterceptorKeyboardMouseReadClass')]
    [string]$Service,
    [switch]$Disable,
    [string[]]$OnlyClass,
    [object[]]$Restore,
    [switch]$CheckOnly,
    [switch]$RequireRegistered,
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
if($CheckOnly -and ($Disable -or $Restore)){throw 'Use the registration check without a removal or rollback.'}
if($RequireRegistered -and !$CheckOnly){throw 'Use RequireRegistered with CheckOnly.'}
if(!$Disable -and !$Restore -and !$CheckOnly){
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
function Read-FilterValue($Key,[string]$Name) {
    $value=$Key.GetValue($Name)
    if($null -eq $value){return $null}
    if($value -isnot [string[]]){throw "Invalid class filter value: $Name"}
    return ,$value
}
function Test-SameFilterValue($Left,$Right) {
    return (($null -eq $Left) -eq ($null -eq $Right)) -and (($Left -join "`0") -ceq ($Right -join "`0"))
}
function Write-FilterValue($Key,[string]$Name,$Value) {
    if($null -eq $Value){$Key.DeleteValue($Name,$false)}
    else{$Key.SetValue($Name,[string[]]$Value,[Microsoft.Win32.RegistryValueKind]::MultiString)}
}
$path='SYSTEM\CurrentControlSet\Control\Class\'
$changes=[Collections.Generic.List[object]]::new()
$written=[Collections.Generic.List[object]]::new()
$mutex=[Threading.Mutex]::new($false,'Global\InterceptorReadClassInstall')
$acquired=$false
try {
    try{$acquired=$mutex.WaitOne(10000)}catch [Threading.AbandonedMutexException]{$acquired=$true}
    if(!$acquired){throw 'Another READ filter installation is in progress.'}
    $rollback=@{}
    foreach($entry in $Restore){
        $name=if($entry.ValueName){$entry.ValueName}else{'UpperFilters'}
        $id=$entry.Key+'/'+$name
        if(!$classes.Contains($entry.Key) -or $name -notin @('UpperFilters','LowerFilters') -or
            $rollback.ContainsKey($id)){throw 'Invalid READ filter rollback entry.'}
        $rollback[$id]=$entry
    }
    foreach($id in $OnlyClass){if(!$classes.Contains($id)){throw "Unexpected class: $id"}}
    $other=@('InterceptorReadClass','InterceptorKeyboardMouseReadClass') | Where-Object {$_ -ine $Service}
    $registered=$false
    $valid=$true
    foreach($class in $classes.GetEnumerator()){
        if($OnlyClass -and $class.Key -notin $OnlyClass){continue}
        $key=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($path+$class.Key)
        if(!$key){throw "Class key unavailable: $($class.Key)"}
        try {
            foreach($name in @('UpperFilters','LowerFilters')){
                $entry=$rollback[$class.Key+'/'+$name]
                if($Restore -and !$entry){continue}
                $old=Read-FilterValue $key $name
                $upper=$name -eq 'UpperFilters'
                if($Restore){
                    $next=$entry.Before
                    if(Test-SameFilterValue $old $next){continue}
                    if(!(Test-SameFilterValue $old $entry.After)){throw 'The class filters changed after installation.'}
                    if($upper -and $class.Value -notin $next){throw 'The rollback snapshot is missing the class driver.'}
                }else{
                    if($upper -and $class.Value -notin $old){throw "Required Windows class driver missing: $($class.Value)"}
                    if(!$Disable -and $other -in $old){throw "Another READ filter is registered: $other"}
                    if($Service -in $old){$registered=$true}
                    if($CheckOnly){
                        if($upper){
                            $valid=$valid -and $old[-1] -ieq $Service -and @($old | Where-Object {$_ -ieq $Service}).Count -eq 1
                        }else{$valid=$valid -and $Service -notin $old}
                        continue
                    }
                    if((!$upper -or $Disable) -and $Service -notin $old){continue}
                    $next=[string[]]@($old | Where-Object {$_ -ine $Service})
                    if($upper -and !$Disable){$next+=$Service}
                    if(!$next.Length){$next=$null}
                }
                if(!(Test-SameFilterValue $old $next)){
                    $changes.Add([pscustomobject]@{Key=$class.Key;ValueName=$name;Before=$old;After=$next})
                }
            }
        } finally {$key.Dispose()}
    }
    if($CheckOnly){if($PassThru){if($RequireRegistered){$valid}else{$registered}};return}
    if(!$changes.Count){Write-Host 'The requested filter state is already configured.';return}
    $operation=if($Restore){'Restore class filter order'}elseif($Disable){'Remove'}else{'Append above the Windows class drivers'}
    if(!$PSCmdlet.ShouldProcess($Service,$operation)){return}
    foreach($change in $changes){
        $key=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($path+$change.Key,$true)
        if(!$key){throw "Class key unavailable: $($change.Key)"}
        try {
            $current=Read-FilterValue $key $change.ValueName
            if(!(Test-SameFilterValue $current $change.Before)){throw 'The class filters changed concurrently.'}
            Write-FilterValue $key $change.ValueName $change.After
            $written.Add($change)
        } finally {$key.Dispose()}
    }
} catch {
    $failure=$_
    for($i=$written.Count-1;$i -ge 0;$i--){
        $change=$written[$i]
        try {
            $key=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($path+$change.Key,$true)
            if(!$key){throw "Class key unavailable: $($change.Key)"}
            try {
                $current=Read-FilterValue $key $change.ValueName
                if(Test-SameFilterValue $current $change.After){Write-FilterValue $key $change.ValueName $change.Before}
                else{Write-Warning "The class filters changed before rollback: $($change.Key) $($change.ValueName)"}
            } finally {$key.Dispose()}
        } catch {Write-Warning "READ filter rollback failed: $($_.Exception.Message)"}
    }
    throw $failure
} finally {
    if($acquired){$mutex.ReleaseMutex()}
    $mutex.Dispose()
}
Write-Host 'The new filters take effect after the device stacks restart.'

if($PassThru){if($IncludeSnapshot){$written}else{$written | ForEach-Object Key | Select-Object -Unique}}
