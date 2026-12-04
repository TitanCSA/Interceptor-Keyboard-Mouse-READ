# Build the user-mode tools

Use 64-bit Windows PowerShell, Visual Studio 2022 C++ tools for x64 and CMake 3.20 or newer. The graphical viewer also uses .NET Framework 4.6 reference assemblies. Its build script can download the pinned Microsoft reference package when needed.

```powershell
.\Build.ps1
.\Build.ps1 -Target ExamplesConsole
.\Build.ps1 -Target ExamplesUI
.\Build.ps1 -Target InstallerConsole
```

The default build creates all the demo examples and both launchers. By default, intermediate and output files live in `obj/PublicBuild`. The graphical viewer build runs an offline self-test. Use a new directory when calling the installer build directly:

```powershell
.\Installer\Build.ps1 -OutputDirectory C:\BuildInputs\Installers
```

This command uses the Microsoft-signed demo payload tracked under `Installer/UI/Package/Payload`. Pass `-Payload` to select an extracted matching production payload. The build compiles the user-mode tools and packages the supplied driver binaries.

Both installer executables run their installation and removal actions without PowerShell. On a test machine, `InterceptorSetupConsole.exe --verify-package` checks the embedded driver signatures and INF without installing the driver.

The SDK ZIP builds the console examples by running `cmake -S . -B build -A x64` and `cmake --build build --config Release`.
