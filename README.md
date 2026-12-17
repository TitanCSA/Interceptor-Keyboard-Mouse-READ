# Interceptor Keyboard Mouse READ

Interceptor Keyboard Mouse READ is a Microsoft-signed Windows x64 kernel filter with a C++17 SDK. It captures keyboard and mouse input as it returns from the Windows class-driver read path. Applications can identify the source, modify or drop an input, and forward an input through a selected keyboard or mouse endpoint.

[Download the demo](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/latest) · [Installation](#install-and-use) · [C++ API](#c-sdk) · [SDK download](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/download/demo-1.0.11.30-r1/Interceptor-Keyboard-Mouse-READ-SDK-1.0.11.30.zip) · [Commercial edition](https://titancsa.github.io/about/evidence/#release-contact)

<!-- full-version-contact:start -->
> [!IMPORTANT]
> **Version without the one-hour demo limit**
>
> On [Discord](https://discord.com/app), add **`titancsa`** and mention Interceptor Keyboard Mouse READ. [Support and purchase contact](https://titancsa.github.io/about/evidence/#release-contact).
<!-- full-version-contact:end -->

<!-- simple-start:start -->
## First steps

1. Download the [demo installer](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/download/demo-1.0.11.30-r1/InterceptorSetup.exe), or download and extract the [demo ZIP](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/tag/demo-1.0.11.30-r1) on **Windows 10 or Windows 11 x64**.
2. Run `InterceptorSetup.exe` as administrator and choose **Yes** to install. Restart Windows if setup asks.
3. Run [`InterceptorExampleUI.exe`](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/download/demo-1.0.11.30-r1/InterceptorExampleUI.exe) as administrator, then press a key or move the mouse. The viewer displays and forwards the input. Click **Stop** before running another example.

If another Interceptor mapper is installed, uninstall it with its own installer and restart before installing READ. Use the SDK and installer from the same edition.

[English project guide](https://titancsa.github.io/projects/interceptor-keyboard-mouse-read/) · [Premier essai en français](https://titancsa.github.io/fr/essayer-interceptor-read/) · [Support and purchase contact](https://titancsa.github.io/about/evidence/#release-contact)
<!-- simple-start:end -->

## Release activation help

The NetworkPilot3 Company package includes an updated activation tool and C++ SDK.
Use `InterceptorActivation.exe --diagnose-network` for a key-free HTTPS check.
If your application calls the SDK directly, rebuild it with the matching Release SDK.
Demo users can skip this step.

Error 12175 indicates a response decoding failure with WinINet or an HTTPS
validation failure with WinHTTP. For a separate connectivity check,
[download the standalone Windows x64 diagnostic](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse/releases/download/v1.0.5.4-demo-r5/Release-NetworkCheck-Pilot3.zip).
Keep your license key private when sharing a report.

## Choose READ for per-device remapping across applications

Use the built-in Windows Raw Input API when your own application needs to distinguish two keyboards or mice. Use READ when your application needs to change or forward input from one selected physical device before other Windows applications receive it. The two-keyboard example uses the full device ID and swaps both press and release transitions on just one keyboard. [Windows input guide](https://titancsa.github.io/guides/windows-raw-input-or-read/) · [Guide en français](https://titancsa.github.io/fr/raw-input-ou-interceptor-read/) · [C++ example](docs/SELECTED-KEYBOARD.md)

## Input viewer preview

<details>
<summary>Keyboard and mouse tabs</summary>

These previews come from the READ demo viewer's render mode and show simulated inputs.

| Keyboard | Mouse |
| --- | --- |
| ![READ viewer keyboard tab with two held keys](docs/images/read-viewer-keyboard.png) | ![READ viewer mouse tab with button, movement and wheel values](docs/images/read-viewer-mouse.png) |

</details>

## Downloads and editions

| Edition | Version | Contents |
| --- | --- | --- |
| [Demo](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/tag/demo-1.0.11.30-r1) | 1.0.11.30 | Graphical and console installers, a graphical input viewer, seven console examples and the C++ SDK. |
| [Standalone demo SDK](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/download/demo-1.0.11.30-r1/Interceptor-Keyboard-Mouse-READ-SDK-1.0.11.30.zip) | 1.0.11.30 | Two C++ SDK files and buildable examples for an installed demo driver. |
| [Commercial company ZIP](https://licences.configcsa.com/interceptor-keyboard-mouse-read) | 1.0.10.21 | Graphical and console installers, the activation utility, and the matching C++ SDK with `Verification(key)`. Delivered after purchase. |

Both distribution ZIPs include the Microsoft-signed driver and catalog. The demo allows one hour from the first successful capture in each Windows kernel boot. All applications using the demo share that allowance. When the allowance expires, capture releases and physical input passes through to Windows. Use **Restart** to begin a new kernel boot.

## Install and use

Run the graphical installer from the extracted ZIP. Select **Yes** to install or update, **No** to uninstall, or **Cancel** to close. For scripted setup, open an elevated PowerShell session in the extracted ZIP directory and run:

```powershell
.\InterceptorSetupConsole.exe /install
.\InterceptorSetupConsole.exe /uninstall
```

Exit code `0` means the operation completed. Exit code `3010` requests a Windows restart. After an uninstall that requests a restart, run uninstall again to finish removing the package. The [installation guide](docs/INSTALLATION.md) covers both interfaces.

### Activate the commercial edition

Run `InterceptorActivation.exe` from the company ZIP and enter the key for this edition. An application can also activate the installed driver through the company SDK:

```cpp
#include "InterceptorRead.h"

// Call this before Receive, Send or ListDevices.
const auto result = InterceptorRead::Verification(key);
```

Check `result` before opening capture. A failed result includes `stage`, `reason`, `error` and `message`. Activation lasts until the driver reloads or Windows restarts. If building your own application, compile `InterceptorRead/InterceptorRead.cpp` once and link `winhttp.lib`. The company ZIP includes a CMake project that sets this up.

## How it works

The filter processes completed reads from the Windows keyboard and mouse class stacks. With capture active, it queues intercepted inputs in the driver and notifies the SDK. With capture closed, physical input continues through the normal Windows path. Keyboard and mouse reports are exposed as class input packets.

1. The first call to `Receive`, `Send`, or `ListDevices` opens capture for the process. One capture owner can use the driver at a time.
2. `Receive` drains the inputs available in the kernel queue as a batch. Each entry carries its originating `DeviceID`.
3. The application can leave the packet unchanged, edit it, assign a compatible destination, or drop it by omitting the call to `Send`.
4. Each call to `Send` queues one packet for the selected endpoint. The call accepts a packet received earlier or one built by the application. Successful completion means the driver accepted the packet into the destination queue.

The capture queue holds up to **16,384 inputs**. If it fills or pending input stops progressing, the driver ends capture and returns physical input to Windows. `Receive` reports an error on the affected context. Close that context and open a new one to resume capture. Call `Close()` to release capture and restore passthrough while the application continues running. Exiting the application also releases capture.

## SDK and packages

The public release ships the Windows x64 demo SDK as a [C++17 source ZIP](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/download/demo-1.0.11.30-r1/Interceptor-Keyboard-Mouse-READ-SDK-1.0.11.30.zip). Use the [matching driver and SDK guide](https://github.com/TitanCSA/sdk-packages/tree/main/projects/Interceptor-Keyboard-Mouse-READ#readme) and [build the first SDK check](https://titancsa.github.io/projects/interceptor-keyboard-mouse-read/#first-sdk-check). The first check opens and closes capture and starts the demo clock when the demo driver is installed.

## C++ SDK

Use the two files in [InterceptorRead](InterceptorRead). In your Windows x64 C++17 project, add `InterceptorRead.cpp` once and include `InterceptorRead.h`. Use the pair shipped with your edition.

| Function | What it does |
| --- | --- |
| `Receive(timeout = INFINITE)` | Returns a `std::vector<Input>`. The timeout is in milliseconds. Use `0` to poll. An expired wait returns an empty vector. |
| `Send(const Input& input)` | Queues one input for the endpoint identified by `input.DeviceID`. |
| `ListDevices()` | Returns a `std::vector<DeviceId>` containing the keyboard and mouse endpoints the driver has observed. |
| `Close()` | Releases capture and lets Windows receive physical input normally. A pending `Receive` reports `ERROR_OPERATION_ABORTED`. |
| `Verification(const std::string& key)` | Authorizes the commercial driver before capture and returns a structured result. Included in the company SDK. |

The capture functions report Windows errors through `std::system_error`. The [API reference](docs/API.md) includes signatures and a buildable example.

### Device IDs and packets

`Input::DeviceID` contains `endpoint`, `type`, and `unit_id`. Use `type` to choose between `input.packet.keyboard` and `input.packet.mouse`. The keyboard packet carries a scan code and transition flags. The mouse packet carries movement, button and wheel data.

For same-device forwarding, keep the input's original ID. To redirect an input, choose an ID of the matching type from `ListDevices()`. IDs identify the current Windows endpoint and can become stale on unplug or reconnect. Refresh the list after reconnecting a device. If a freshly connected device has yet to appear, type a key or move the mouse so its first report can reach the driver.

[Remap a single keyboard while forwarding the other devices](docs/SELECTED-KEYBOARD.md).

### Minimal example: remap and forward one batch

This example turns F1 into F2 for ordinary keyboard scan-code reports. It forwards both press and release transitions and passes all other inputs through unchanged.

```cpp
#include "InterceptorRead.h"
#include <iostream>

int main() {
    try {
        constexpr unsigned extendedFlags = 0x0006;  // E0 and E1 prefixes
        for (auto input : InterceptorRead::Receive(1000)) {
            if (input.DeviceID.type == InterceptorRead::DeviceType::Keyboard) {
                auto& key = input.packet.keyboard;
                if ((key.flags & extendedFlags) == 0 && key.make_code == 0x3B)
                    key.make_code = 0x3C;  // F1 to F2
            }
            InterceptorRead::Send(input);
        }
        return 0;
    } catch (const std::system_error& error) {
        std::cerr << error.what() << '\n';
        return 1;
    }
}
```

For continuous remapping, repeat the receive loop and apply the same mapping to both transitions. To block an input, skip `Send` for that entry.

## Examples

Open the graphical viewer to inspect keyboard and mouse input by endpoint. Observe and Stop control capture, and the viewer forwards input while it is active.

The [seven console examples](Examples/Console) cover swapping H and J, typing hello with Ctrl+H, inverting mouse Y, printing and blocking keyboard or mouse input, minimal keyboard remapping, and sending horizontal mouse movement. The release includes the viewer, the compiled examples and the matching SDK as separate downloads.

## Build from source

Use Visual Studio 2022 C++ tools and CMake 3.20 or newer. From the repository root, build the [demo SDK examples](Examples/Console):

```powershell
cmake -S . -B build -A x64
cmake --build build --config Release
```

The console examples and native viewer bridge are built under `build\Release`. Run `.\Build.ps1` from the repository root to build the complete user-mode bundle, including the graphical viewer and both launchers.

To rebuild both launchers with the signed demo payload supplied in this repository, choose a new output directory:

```powershell
.\Installer\Build.ps1 -OutputDirectory C:\BuildInputs\Installers
```

[Installer/UI](Installer/UI) and [Installer/Console](Installer/Console) contain the two launcher interfaces. [Installer](Installer) also contains the shared launcher, manifest and build script. The installer build packages the supplied signed driver payload. The current kernel driver is distributed in binary form.

## Compatibility and troubleshooting

Demo 1.0.11.30 restores normal Windows input when a capture application stalls with input pending. Another application can then open a capture context without restarting Windows.

READ supports Windows x64 keyboard and mouse paths that provide input through the class-driver read interface. Coverage depends on the device and its Windows driver stack. Controller support is available through the separate [Interceptor Gamepad & Controller](https://github.com/TitanCSA/Interceptor-Gamepad-Controller) project. Use each edition's matching SDK and installer.

Queue and input tests on Windows 10 and Windows 11 Hyper-V guests used virtual HID devices to check concurrent input, cross-device routing, process exit, queue overflow and device reconnects. For the Microsoft-signed demo 1.0.11.27, the startup check received keyboard and mouse events on Windows 10 22H2 after installation and restart, before any device reconnection. See the [startup report and package hash](https://titancsa.github.io/assets/interceptor-read-startup-validation-2026-12-04.json) and the [version-specific compatibility notes](docs/COMPATIBILITY.md).

| Symptom | What to check |
| --- | --- |
| Setup asks for a restart | Restart Windows. If you were uninstalling, run uninstall again after the reboot. |
| Keyboard or mouse only works after reconnecting after a restart | Check the installed READ version. If you still see the issue on demo 1.0.11.27 or later, include your device model and connection type, Windows build and READ version in an issue. See [startup recovery](docs/INSTALLATION.md#resolve-a-setup-or-startup-problem). |
| Cannot open the filter | Verify that setup completed, the driver and SDK match, and the example is running as administrator. |
| Capture is busy | Close the other application using READ, then reopen your application. |
| The commercial driver rejects capture | Activate the installed driver with `InterceptorActivation.exe` or `Verification(key)`. Repeat after a driver reload or restart. |
| A device is missing or sending fails after reconnect | Try physical input from the device and refresh `ListDevices()` before forwarding to that endpoint. |
| `Receive` reports `ERROR_MORE_DATA` | Drain the queue again and process received batches more promptly. Handle each input transition consistently. |

## License and support

The user-mode source, examples, build scripts and documentation are covered by the [MIT license](LICENSE). The prebuilt demo driver, INF files and catalogs have [separate binary distribution terms](licenses/BINARY-LICENSE.txt). The commercial edition has its own distribution terms.

Use the filter on systems you administer or where you have permission to change input behavior. For purchase or activation support, use the [commercial support contact](https://titancsa.github.io/about/evidence/#release-contact). For repository issues, include your Windows build, edition and version, the relevant error, and steps to reproduce. Keep activation keys out of reports.

## Session recovery

Rebuild with both matching SDK files. If capture stalls, Receive can return an empty batch. Call Receive again to resume. After a failed Send, discard the stale batch. Call Close when suspending capture, including when a foreground-only application loses focus.
