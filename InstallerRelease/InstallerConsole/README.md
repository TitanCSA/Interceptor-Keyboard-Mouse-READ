# Console installer

Build with `..\Build.ps1 -Target InstallerConsole` after importing the matching
Microsoft-signed package. The result is a single EXE:
`bin/InstallerConsole/InterceptorSetupConsole.exe`.

- `/install`: install or repair the driver.
- `/uninstall`: clear local authorization and uninstall the driver.
- `--self-test`: verify embedded resources and arguments without installation.

Run install/uninstall as administrator. Installation needs no key or Internet.
After installation, call `Interceptor::Verification(key)` or open
`InterceptorActivation.exe`. There is no TPM or hardware enrollment.

Exit codes include 0 (completed), 3010 (restart required), 1223 (UAC cancelled),
87 (bad arguments), 1618 (another setup operation), 1638 (conflicting edition),
1460 (timeout), and 1 (failure). Windows is never restarted automatically.
A development preview refuses installation until Microsoft signing is complete.

See [the main guide](../README.md) and [administration](../docs/Administration.md).
