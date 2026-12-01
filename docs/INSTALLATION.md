# Installation and removal

Download the demo [release](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/latest) on Windows 10 or Windows 11 x64. If an overlapping Interceptor mapper is installed, remove it with its own installer and restart first.

1. Extract the package and run `InterceptorSetup.exe` as administrator.
2. Select **Yes** to install or update. Restart if requested.
3. Open `InterceptorExampleUI.exe` and select a keyboard or mouse tab. The viewer forwards READ inputs while displaying their state.
4. Use **Stop** before closing or switching to a console example.

The console installer accepts `/install` and `/uninstall`. Exit code `3010` requires a restart. Rerun uninstall after that restart to finish cleanup.

For the commercial edition, use the company ZIP and its matching SDK. Run `InterceptorActivation.exe` or call `InterceptorRead::Verification(key)` before opening capture.
