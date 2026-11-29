. (Join-Path $PSScriptRoot 'Common.ps1')
$code=1;$logged=$false
try {
    Assert-Administrator;Enter-InterceptorOperation;Assert-InterceptorInstallationBoundary
    Import-InterceptorRecoveryAssembly
    $state=Read-InterceptorState
    if(!$state -or $state.PendingUninstall -or !$state.ControllerAssociation.Pending){$code=0}
    else {
        Start-InterceptorLog 'complete-association';$logged=$true
        $payload=Join-Path $PSScriptRoot 'Payload'
        Assert-InterceptorPayload $payload|Out-Null
        $expected=(Get-FileHash -LiteralPath (Join-Path $payload 'InterceptorKeyboardMouse.sys') -Algorithm SHA256).Hash
        $expectedRead=(Get-FileHash -LiteralPath (Join-Path $payload ($script:InterceptorReadService+'.sys')) -Algorithm SHA256).Hash
        if($state.ControllerAssociation.DriverSHA256 -cne $expected -or
           ($state.ControllerAssociation.ReadDriverSHA256 -and $state.ControllerAssociation.ReadDriverSHA256 -cne $expectedRead)){
            throw 'This installer does not match the driver pair that requested the pending association.'
        }
        $boot=(Get-CimInstance Win32_OperatingSystem).LastBootUpTime.ToUniversalTime().ToString('o')
        if($state.ControllerAssociation.Boot -eq $boot){
            Write-Host 'Windows doit redemarrer avant la suite des associations. Aucun peripherique redemarre par ce script.';$code=3010
        } else {
            if((Get-InterceptorInstalledDriverHash $script:InterceptorService -RequireRunning) -cne $expected -or
               (Get-InterceptorInstalledDriverHash $script:InterceptorReadService) -cne $expectedRead -or
               !(Set-InterceptorReadBinding -Service $script:InterceptorReadService -CheckOnly -RequireRegistered)){
                throw 'The expected READ driver pair is unavailable after restart. Association remains pending.'
            }
            $helper=Join-Path $payload 'InterceptorExample.exe'
            if((Invoke-InterceptorSetupHelper $helper @('--status') 20000) -ne 0){throw 'API du pilote indisponible apres redemarrage.'}
            # Include devices first connected after the initial installation
            # in the same protected restoration journal before editing filters.
            Set-InterceptorPhase 'Resume pending device association'
            $state=Save-InterceptorBaseline
            $script:InterceptorBeforeSetup=Get-InterceptorSetupState $helper
            # Finish only the deferred input associations. Do not repeat mapper
            # installation or rebind the root control endpoint on every launch.
            $code=Invoke-InterceptorSetupHelper $helper @('--init-all','--quiet')
            if($code -notin @(0,3010)){$state.ControllerAssociation.LastError=$code;Write-InterceptorState $state;throw ('Input initialization failed: '+$code)}
            Set-InterceptorPhase 'Verify Windows device startup'
            $code=Wait-InterceptorSetupDevices $helper $script:InterceptorBeforeSetup -RestartRequested:($code -eq 3010)
            $state=Read-InterceptorState
            $state.ControllerAssociation.Pending=($code -ne 0)
            $state.ControllerAssociation.Boot=$boot
            $state.ControllerAssociation.LastError=if($code -in @(0,3010)){0}else{$code}
            Write-InterceptorState $state
            if($code -notin @(0,3010)){throw ('Association des manettes en echec : '+$code)}
            Write-Host $(if($code -eq 0){'Associations terminees. La capture reste a verifier dans le diagnostic.'}else{'Manettes associees ; Windows demande un dernier redemarrage pour charger leurs filtres.'})
        }
    }
    if($logged){Complete-InterceptorOperation $code}
}catch{$code=if($logged){Write-InterceptorFailure $_}else{Write-Host $_.Exception.ToString();if($script:InterceptorLastExitCode -notin @(0,3010)){$script:InterceptorLastExitCode}else{1}}}
finally{try{if($logged){Stop-Transcript|Out-Null}}finally{Exit-InterceptorOperation}}
exit $code
