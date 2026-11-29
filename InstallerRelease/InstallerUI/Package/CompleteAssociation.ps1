. (Join-Path $PSScriptRoot 'Common.ps1')
$code=1;$logged=$false
try {
    Assert-Administrator;Enter-InterceptorOperation
    Import-InterceptorRecoveryAssembly
    $state=Read-InterceptorState
    if(!$state -or $state.PendingUninstall -or !$state.ControllerAssociation){$code=0}
    else {
        Start-InterceptorLog 'complete-association';$logged=$true
        $payload=Join-Path $PSScriptRoot 'Payload'
        Assert-InterceptorPayload $payload|Out-Null
        Assert-InterceptorUsbPackage $payload
        $expected=(Get-FileHash -LiteralPath (Join-Path $payload 'InterceptorKeyboardMouseRelease.sys') -Algorithm SHA256).Hash
        $expectedRead=(Get-FileHash -LiteralPath (Join-Path $payload ($script:InterceptorReadService+'.sys')) -Algorithm SHA256).Hash
        if($state.ControllerAssociation.DriverSHA256 -cne $expected -or
           ($state.ControllerAssociation.ReadDriverSHA256 -and $state.ControllerAssociation.ReadDriverSHA256 -cne $expectedRead)){
            throw 'This installer does not match the driver pair that requested the pending association.'
        }
        $boot=(Get-CimInstance Win32_OperatingSystem).LastBootUpTime.ToUniversalTime().ToString('o')
        if(!$state.ControllerAssociation.Pending -and $state.ControllerAssociation.UsbMigrationVerified){$code=0}
        elseif($state.ControllerAssociation.Pending -and $state.ControllerAssociation.Boot -eq $boot){
            Write-Host 'Windows doit redemarrer avant la suite des associations. Aucun peripherique redemarre par ce script.';$code=3010
        } else {
            if((Get-InterceptorInstalledDriverHash $script:InterceptorService -RequireRunning) -cne $expected -or
               (Get-InterceptorInstalledDriverHash $script:InterceptorReadService) -cne $expectedRead -or
               !(Set-InterceptorReadBinding -Service $script:InterceptorReadService -CheckOnly)){
                throw 'The expected READ driver pair is unavailable after restart. Association remains pending.'
            }
            $helper=Join-Path $payload 'InterceptorExample.exe'
            if((Invoke-InterceptorSetupHelper $helper @('--status')) -ne 0){throw 'API du pilote indisponible apres redemarrage.'}
            # Include devices first connected after the initial installation
            # in the same protected restoration journal before editing filters.
            Set-InterceptorPhase 'Resume pending device association'
            $state=Save-InterceptorBaseline
            $script:InterceptorBeforeSetup=Get-InterceptorSetupState $helper
            # Finish only the deferred input associations. Do not repeat mapper
            # installation or rebind the root control endpoint on every launch.
            # Older installers could clear Pending when an older loaded backend
            # silently skipped XUSB. Missing proof requires verification again,
            # even when that journal currently says Pending=false.
            $state.ControllerAssociation.Pending=$true
            $state.ControllerAssociation|Add-Member -NotePropertyName UsbMigrationVerified -NotePropertyValue $false -Force
            Write-InterceptorState $state
            try{$code=Initialize-InterceptorKeyboardMouseReleaseControllers $helper}
            catch{$state.ControllerAssociation.LastError=1;Write-InterceptorState $state;throw}
            Set-InterceptorPhase 'Verify Windows device startup'
            $code=Wait-InterceptorSetupDevices $helper $script:InterceptorBeforeSetup -RestartRequested:($code -eq 3010)
            if($code -eq 0 -and (Invoke-InterceptorSetupHelper $helper @('--activation-status') 20000) -ne 0){
                throw 'Release activation interface did not respond after restart. See the driver and SDK versions above.'
            }
            $state=Read-InterceptorState
            $state.ControllerAssociation.Pending=($code -ne 0)
            $state.ControllerAssociation.UsbMigrationVerified=($code -eq 0)
            $state.ControllerAssociation.Boot=$boot
            $state.ControllerAssociation.LastError=if($code -in @(0,3010)){0}else{$code}
            Write-InterceptorState $state
            if($code -notin @(0,3010)){throw ('Association des manettes en echec : '+$code)}
            Write-Host $(if($code -eq 0){'Associations completed with the loaded USB backend. Verify capture in diagnostics.'}else{'Association remains pending. Restart Windows normally and reopen this installer to finish loading the driver or controller filters.'})
        }
    }
    if($logged){Complete-InterceptorOperation $code}
}catch{$code=if($logged){Write-InterceptorFailure $_}else{Write-Host $_.Exception.ToString();if($script:InterceptorLastExitCode -notin @(0,3010)){$script:InterceptorLastExitCode}else{1}}}
finally{try{if($logged){Stop-Transcript|Out-Null}}finally{Exit-InterceptorOperation}}
exit $code
