# READ console examples

Compile with `Build.ps1 -Target ExamplesConsole` at the repository root, or download the prebuilt **Examples** ZIP from [Releases](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/latest). These examples use the demo READ SDK and the signed demo driver. Run each as administrator, one capture process at a time.

| Example | Behavior |
| --- | --- |
| `01_Keyboard_Swap_H_J` | Swaps H and J scan codes, including press and release. |
| `02_Keyboard_Ctrl_H_Hello` | Consumes Ctrl+H from one keyboard and types hello through that endpoint. |
| `03_Mouse_Invert_Y` | Inverts vertical relative or absolute mouse movement. |
| `05_Keyboard_Block_And_Print` | Prints and consumes keyboard packets. Escape stops capture. |
| `06_Mouse_Block_And_Print` | Prints and consumes mouse packets. Escape stops capture. |
| `08_Keyboard_Minimal` | Remaps H to J using only a receive and send loop. |
| `09_Mouse_Move_Horizontal` | Accepts a signed relative X count and sends one mouse packet. Enter q or press Escape to exit. |

The letter examples use scan codes on a US keyboard layout. The console logs show keyboard or mouse endpoint IDs from the current Windows session.
