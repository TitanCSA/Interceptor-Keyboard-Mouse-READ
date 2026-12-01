# Demo validation

The Windows x64 demo package contains the Microsoft-signed class filter and resident demo clock. The allowance starts with the first successful capture and lasts one hour per Windows kernel boot.

| Hyper-V guest | Installed demo | SDK session | Console uninstall |
| --- | --- | --- | --- |
| Windows 10 22H2, build 19045.3803 | Driver loaded after restart | Source SDK, vcpkg, Conan, native NuGet and Go | Restarted after exit 3010, then exited 0 |
| Windows 11 26H2, build 26300.10075 | Driver loaded after restart | Source SDK, vcpkg, Conan and native NuGet | Restarted after exit 3010, then exited 0 |

Both guests had zero READ class filters, running READ services or matching Driver Store packages after removal. The SDK session check called `ListDevices()` and `Close()`. Separate queue tests used virtual HID fixtures. See the [published demo hashes, test scope and results](https://titancsa.github.io/assets/interceptor-read-sdk-smoke-2026-12-01.json).
