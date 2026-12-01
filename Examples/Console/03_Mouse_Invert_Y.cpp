#include "InterceptorRead.h"
#include <iostream>
#include <algorithm>
#include <limits>

int main() try {
    using namespace InterceptorRead;
    std::cout << "Invert vertical mouse motion and forward the remaining fields.\n" << std::flush;
    constexpr std::uint16_t mouseAbsolute = 0x0001;
    for (;;) {
        for (auto input : Receive()) {
            if (input.DeviceID.type == DeviceType::Mouse) {
                auto& mouse = input.packet.mouse;
                if (mouse.flags & mouseAbsolute) mouse.y = 65535 - std::clamp(mouse.y, 0, 65535);
                else if (mouse.y == (std::numeric_limits<std::int32_t>::min)())
                    mouse.y = (std::numeric_limits<std::int32_t>::max)();
                else mouse.y = -mouse.y;
            }
            Send(input);
        }
    }
} catch (const std::exception& error) {
    std::cerr << error.what() << '\n';
    return 1;
}
