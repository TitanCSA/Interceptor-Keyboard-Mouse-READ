# Graphical installer

Build with `..\Build.ps1 -Target InstallerUI` after importing the matching
Microsoft-signed package. `bin/InstallerUI/InterceptorSetup.exe` is one EXE
containing setup, recovery and the driver package.

The interface displays Windows driver state, detected devices, diagnostics and
restart requirements. Installation requires no key or Internet. After installation,
use `InterceptorActivation.exe` or `Interceptor::Verification(key)` from a standard interactive
account to authorize the driver. No TPM or hardware enrollment is used.

The SDK handles verification directly over HTTPS. Uninstall restores physical
input passthrough and the shared customer key remains usable. Windows restarts only when the user requests it.

Before Microsoft signing, a development preview verifies its embedded resources
but refuses installation. See [the main guide](../README.md).
