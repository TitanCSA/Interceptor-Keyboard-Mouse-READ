# C++ API

Compile `InterceptorRead/InterceptorRead.cpp` once and include `InterceptorRead.h`. CMake projects can link `InterceptorRead::SDK`. The SDK for each edition consists of these two files.

| API | Behavior |
| --- | --- |
| `Receive(DWORD timeout = INFINITE)` | Drains available keyboard and mouse inputs into a vector. The timeout is in milliseconds. Use zero to poll. An expired wait returns an empty vector. |
| `Send(const Input& input)` | Queues a single packet for its `DeviceID`. Forward the packet as received, change its fields, or assign a currently observed endpoint of the same type. |
| `ListDevices()` | Lists observed endpoints by endpoint, type and unit identifier. Refresh after changing the hardware topology. |
| `Close()` | Releases capture and lets Windows receive physical input normally. A pending `Receive` reports `ERROR_OPERATION_ABORTED`. |
| `Verification(const std::string& key)` | Activates the commercial driver until reload or restart. The implementation and matching headers come with the company ZIP. |

The first input call opens capture and requires the matching installed driver. One owner is supported at a time. An intercepted entry left unsent is consumed. The queue retains up to 16,384 entries. If it fills or queued input stops progressing, the driver revokes capture and returns physical input to Windows. Close the failed context and open a new one to resume capture.

`Input::DeviceID.type` selects `packet.keyboard` or `packet.mouse`. Keep press and release transitions consistent if transforming a key or button. The public SDK relies on Windows x64 C++17.

[Console examples](../Examples/Console) ? [SDK reference](https://licences.configcsa.com/interceptor-keyboard-mouse-read/sdk)
