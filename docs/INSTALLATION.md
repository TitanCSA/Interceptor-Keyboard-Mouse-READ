# Installation and removal

Download the demo [release](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/latest) on Windows 10 or Windows 11 x64. If an overlapping Interceptor mapper is installed, remove it with its own installer and restart first.

1. Extract the package and run `InterceptorSetup.exe` as administrator.
2. Select **Yes** to install or update. Restart if requested.
3. Open `InterceptorExampleUI.exe` and select a keyboard or mouse tab. The viewer forwards READ inputs while displaying their state.
4. Use **Stop** before closing or switching to a console example.

The console installer accepts `/install` and `/uninstall`. Exit code `3010` requires a restart. Rerun uninstall after that restart to finish cleanup.

For the commercial edition, use the company ZIP and its matching SDK. Run `InterceptorActivation.exe` or call `InterceptorRead::Verification(key)` before opening capture.

## Resolve a setup or startup problem

| Symptom | Action |
| --- | --- |
| Setup asks you to remove a previous input mapper | Remove that edition with its own installer. Use Windows **Restart**, then run the READ installer. |
| Setup returns `3010` | Restart Windows. If you were uninstalling, run the matching READ installer with `/uninstall` again after the restart. |
| The viewer lists no devices | Run it as administrator, close other READ clients and send an input from the device you want to observe. READ discovers endpoints as Windows delivers input to the filter. |
| Setup or capture returns another error | Record the exact message and code, your Windows build, the READ version and edition, and whether it happened before or after restart. |

If Windows gets stuck during startup after an installation, open the [Windows Recovery Environment](https://support.microsoft.com/en-us/windows/experience/backup-recovery/windows-recovery-environment). Try [Safe Mode](https://support.microsoft.com/en-gb/windows/experience/startup-boot/windows-startup-settings) and remove READ with the installer for the installed version if Windows starts there. If you have a restore point from before installation, follow [Microsoft's recovery options](https://support.microsoft.com/en-us/windows/experience/backup-recovery/recovery-options-in-windows) to restore it.

[Report an installation issue](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/issues/new/choose) with the stop code and the timing if Windows crashed. Windows can write a [small memory dump](https://learn.microsoft.com/en-us/troubleshoot/windows-client/performance/read-small-memory-dump-file) in `%SystemRoot%\Minidump`. Send a dump privately through [support](https://titancsa.github.io/about/evidence/#release-contact) if requested.
