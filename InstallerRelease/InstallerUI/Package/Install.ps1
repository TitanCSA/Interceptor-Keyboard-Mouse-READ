. (Join-Path $PSScriptRoot 'Common.ps1')
$code=1;$logged=$false;$readChanges=@();$bindingStarted=$false;$stagingStarted=$false;$existingPackages=@()
try {
    Assert-Administrator
    $payload=Join-Path $PSScriptRoot 'Payload'
    Assert-InterceptorPayload $payload|Out-Null
    Assert-InterceptorUsbPackage $payload
    Get-InterceptorWindowsTool 'pnputil.exe'|Out-Null
    Get-InterceptorWindowsTool 'sc.exe'|Out-Null
    Enter-InterceptorOperation
    Assert-InterceptorInstallationBoundary
    $serviceKey='HKLM:\SYSTEM\CurrentControlSet\Services\'+$script:InterceptorService
    $pendingRemoval=if(Test-Path -LiteralPath $serviceKey){
        (Get-ItemProperty -LiteralPath $serviceKey -ErrorAction Stop).DeleteFlag
    }
    if($pendingRemoval -eq 1){
        Write-Host 'Windows is still removing a previous installation of this edition. Restart Windows normally, then reopen setup.'
        $code=3010
        exit $code
    }
    Start-InterceptorLog 'install';$logged=$true
    Set-InterceptorPhase 'Snapshot original Windows device bindings'
    $baseline=Save-InterceptorBaseline
    $baseline.PendingUninstall=$false;$baseline.FinalizeAttempts=0;Write-InterceptorState $baseline
    $helper=Join-Path $payload 'InterceptorExample.exe'
    $script:InterceptorBeforeSetup=Get-InterceptorSetupState $helper
    $existingPackages=@(Get-InterceptorPackages|ForEach-Object Driver)
    Set-InterceptorPhase 'Prepare protected recovery'
    Remove-InterceptorFinalCleanup
    Install-InterceptorRecovery
    Set-InterceptorPhase 'Stage Microsoft-signed driver packages'
    $stagingStarted=$true
    foreach($name in @('InterceptorKeyboardMouseReleaseKeyboard.inf','InterceptorKeyboardMouseReleaseMouse.inf','InterceptorKeyboardMouseReleaseControl.inf')){Add-InterceptorPackage (Join-Path $payload $name)}
    Set-InterceptorPhase 'Associate supported device instances'
    $bindingStarted=$true
    $code=Invoke-InterceptorSetupHelper $helper @('--install',$payload)
    if($code -notin @(0,3010)){throw ('Device association failed: '+$code)}
    Set-InterceptorPhase 'Register the READ class filter'
    $readChanges=@(Set-InterceptorReadBinding -Service InterceptorKeyboardMouseReadClass)
    if($readChanges.Count){$script:InterceptorNeedsReboot=$true;$code=3010}
    if((Enable-InterceptorManufacturerMappers $baseline $helper) -eq 3010){$code=3010}
    if($script:InterceptorNeedsReboot){$code=3010}
    if($code -eq 0){
        if((Invoke-InterceptorSetupHelper $helper @('--status') 20000) -ne 0){throw 'Driver API did not respond after installation.'}
        Set-InterceptorPhase 'Initialize supported input interfaces'
        $code=Initialize-InterceptorKeyboardMouseReleaseControllers $helper
        if($code -notin @(0,3010)){throw ('Input interface initialization failed: '+$code)}
    }
    if($script:InterceptorNeedsReboot){$code=3010}
    Set-InterceptorPhase 'Verify Windows device startup'
    $code=Wait-InterceptorSetupDevices $helper $script:InterceptorBeforeSetup -RestartRequested:($code -eq 3010)
    if($code -eq 0 -and (Invoke-InterceptorSetupHelper $helper @('--activation-status') 20000) -ne 0){
        throw 'Release activation interface did not respond after installation. See the driver and SDK versions above.'
    }
    if($code -eq 0){
        $payloadVersion=Get-InterceptorPayloadVersion $payload
        # Remove superseded input packages so a disconnected device cannot select
        # an older mapper or the interim filter on its next plug.
        foreach($legacy in @(Get-InterceptorPackages|Where-Object {
            [IO.Path]::GetFileName($_.OriginalFileName) -in @('interceptorkeyboardmousereleasekeyboard.inf','interceptorkeyboardmousereleasemouse.inf') -and
            [version]$_.Version -lt $payloadVersion -and [version]$_.Version -lt [version]'1.0.2.6'
        })){Remove-InterceptorPackage $legacy.Driver}
        if($script:InterceptorNeedsReboot){$code=3010}
    }
    Set-InterceptorPendingControllers $code (Get-FileHash -LiteralPath (Join-Path $payload 'InterceptorKeyboardMouseRelease.sys') -Algorithm SHA256).Hash
    Get-InterceptorPackages|Select-Object Driver,OriginalFileName|ConvertTo-Json|Set-Content -LiteralPath (Join-Path (Get-InterceptorDataRoot) 'packages.json') -Encoding UTF8
    Complete-InterceptorOperation $code
    Write-Host 'Installation verified. Physical input passes through until an application opens capture.'
}catch{
    $code=if($logged){Write-InterceptorFailure $_}else{Write-Host $_.Exception.ToString();if($script:InterceptorLastExitCode -notin @(0,3010)){$script:InterceptorLastExitCode}else{1}}
    $readRestored=$true
    if($readChanges.Count){
        try{Set-InterceptorReadBinding -Service InterceptorKeyboardMouseReadClass -Restore $readChanges | Out-Null}
        catch{$readRestored=$false;Write-Host ('READ filter rollback is pending: '+$_.Exception.Message)}
    }
    $safeToRemove=$false
    if($script:InterceptorProcessTimedOut){
        Write-Host 'A setup command exceeded its deadline. Binding rollback and package deletion are deferred; recovery and operation evidence are retained. Restart Windows normally, then retry.'
    }elseif($bindingStarted){
        try{
            Write-Host 'Restoring Windows input bindings after the failed installation...'
            $oemRestart=Restore-InterceptorManufacturerBindings $baseline
            $restore=if($oemRestart){3010}else{Invoke-InterceptorSetupHelper $helper @('--restore')}
            if($restore -eq 0){
                $remaining=Get-InterceptorSetupState $helper
                $safeToRemove=@($remaining.devices).Count -eq 0
            }
            if(!$safeToRemove){Write-Host ('Restoration is incomplete or needs a restart (code '+$restore+'). Driver packages and recovery files are retained.')}
        }catch{Write-Host ('Restoration failed; driver packages and recovery are retained: '+$_.Exception.Message)}
    }else{$safeToRemove=$true}
    if($stagingStarted -and $safeToRemove -and $readRestored){
        try{foreach($package in (Get-InterceptorPackages|Where-Object {$_.Driver -notin $existingPackages})){Remove-InterceptorPackage $package.Driver}}
        catch{Write-Host ('Owned package cleanup is pending: '+$_.Exception.Message)}
    }
}finally{
    try{if($logged){Stop-Transcript|Out-Null}}finally{Exit-InterceptorOperation}
}
exit $code
