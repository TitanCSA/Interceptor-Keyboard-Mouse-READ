# Remap one keyboard with READ

1. Open the READ demo input viewer as administrator and choose **Keyboard** and **All keyboards**.
2. Press the same key on each keyboard in turn. The **last ID** below the layout shows the current endpoint for each input.
3. Click **Stop** before running your app. Obtain the current `DeviceId` for the chosen keyboard from `ListDevices()` or from a packet returned by `Receive()`. Keep `endpoint`, `type`, and `unit_id` together.

Compare each packet's complete `DeviceID` with that selected ID. This function swaps ordinary H and J scan codes, including press and release transitions, for one keyboard. It forwards all other input unchanged.

```cpp
#include "InterceptorRead.h"

void ForwardOneBatch(const InterceptorRead::DeviceId& selected) {
    for (auto input : InterceptorRead::Receive(1000)) {
        if (input.DeviceID.type == InterceptorRead::DeviceType::Keyboard &&
            input.DeviceID == selected) {
            auto& key = input.packet.keyboard;
            constexpr unsigned extended = 0x0006;  // E0 and E1 prefixes
            if ((key.flags & extended) == 0) {
                if (key.make_code == 0x23)
                    key.make_code = 0x24;  // H to J on a US layout
                else if (key.make_code == 0x24)
                    key.make_code = 0x23;  // J to H on a US layout
            }
        }
        InterceptorRead::Send(input);
    }
}
```

Call `Close()` when your application stops capturing. Send every packet you want Windows to receive. A received packet is dropped if you omit `Send`.

After disconnecting a keyboard, refresh the device list and identify the new endpoint after it sends input. IDs follow the current Windows endpoint and are valid for that attachment. Read the [C++ API](API.md) for packet fields and error handling.
