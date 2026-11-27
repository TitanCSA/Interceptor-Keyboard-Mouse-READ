# Interceptor Keyboard Mouse READ

C++ SDK and examples for Windows x64. The existing API and packet layouts are
retained. The READ driver candidate captures keyboard and mouse input at class
read completion.

Unsigned submission cabinets for Demo 1.0.6.0 and Release 1.0.3.0 have passed
build and package validation. Runtime verification and Windows signing are
pending. This repository provides the user-mode SDK and examples.

## Build the SDK and console examples

```powershell
cmake -S . -B build -G "Visual Studio 17 2022" -A x64
cmake --build build --config Release
```

[Original Interceptor-Keyboard-Mouse documentation](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse#readme)
