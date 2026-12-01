#include "InterceptorRead.h"
#include <iostream>

int main() try {
    using namespace InterceptorRead;
    std::cout << "Print and consume mouse inputs. Press Escape to stop.\n" << std::flush;
    for (;;) {
        bool stop = false;
        for (const auto& input : Receive()) {
            if (!stop && input.DeviceID.type == DeviceType::Keyboard &&
                input.packet.keyboard.make_code == 0x01 &&
                !(input.packet.keyboard.flags & 0x0007)) { // Non-extended Escape press.
                stop = true;
                continue;
            }
            if (stop || input.DeviceID.type != DeviceType::Mouse) {
                Send(input);
                continue;
            }
            const auto& mouse = input.packet.mouse;
            std::cout << "Mouse " << input.DeviceID.endpoint << '/' << input.DeviceID.unit_id
                      << " x=" << mouse.x << " y=" << mouse.y << " buttons=" << mouse.button_flags
                      << " data=" << mouse.button_data << '\n';
        }
        if (stop) return 0;
    }
} catch (const std::exception& error) {
    std::cerr << error.what() << '\n';
    return 1;
}
