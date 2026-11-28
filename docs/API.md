# Interceptor Keyboard Mouse READ SDK reference

[Windows installation and C++ guide](https://licences.configcsa.com/interceptor-keyboard-mouse-read/docs) · [Working console examples](../Examples/Console) · [Public SDK header](../Interceptor/Interceptor.h)

## Build and activate

Compile `Interceptor.cpp` once alongside your C++17 application and include `Interceptor.h`. Use the SDK and driver from the same edition. For the licensed package, run `InterceptorActivation.exe` or use `Interceptor::Verification(key)` with that edition’s key. Activation lasts until driver reload or Windows restart.

## Receive, modify and forward

| Call | Purpose |
|---|---|
| `Init_AllDevices()` | Prepare supported input devices and inspect `ready`, `error` and `reboot_required` before starting capture. |
| `Get_Input_With_Timeout(timeout)` | Wait for a batch of input events. Use a finite timeout if the application must periodically check for shutdown. |
| `Input_Event::Get<Keyboard_Input>()` | Access the keyboard record when present. The scan code and make/break flags are in `stroke`. |
| `Input_Event::Get<Mouse_Input>()` | Access the mouse record when present. Motion and button fields are in `stroke`. |
| `Send_Input(inputs)` | Forward the unblocked events. Check the returned status before proceeding. |
| `Destroy_Context()` | Release the application’s capture context when stopping. |

The [H/J example](../Examples/Console/01_Keyboard_Swap_H_J.cpp) modifies both press and release events and forwards the entire batch. The [mouse example](../Examples/Console/03_Mouse_Invert_Y.cpp) shows how to change movement while preserving button events.

## Switch the driver for a keyboard or mouse

`Get_Input_Driver_Bindings()` lists the detected HID device bindings and their Windows instance IDs. Call `Set_Input_Driver_Mode(instance, true)` to restore the recorded original driver for a compatible device. Pass `false` to switch back to the matching Interceptor driver. Close capture and run the change as administrator. Return code `3010` means Windows needs a restart before the change is complete.

## Troubleshooting

- **Windows error 32** can mean another application holds capture or a different Interceptor edition owns the device. Close other capture apps and verify the installed edition.
- **Setup code 1638** means an incompatible edition is still installed or pending removal. Uninstall that edition and restart Windows before running setup again.
- **Activation issues** can be diagnosed with `InterceptorActivation.exe --diagnose` and `--diagnose-network`. Share error details with support without sharing the key.
