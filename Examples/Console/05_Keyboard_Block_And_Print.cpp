#include "InterceptorRead.h"
#include <iostream>

int main() try {
    using namespace InterceptorRead;
    std::cout << "Print and consume keyboard inputs. Press Escape to stop.\n" << std::flush;
    for (;;) {
        bool stop = false;
        for (const auto& input : Receive()) {
            if (!stop && input.DeviceID.type == DeviceType::Keyboard &&
                input.packet.keyboard.make_code == 0x01 &&
                !(input.packet.keyboard.flags & 0x0007)) { // Non-extended Escape press.
                stop = true;
                continue;
            }
            if (stop || input.DeviceID.type != DeviceType::Keyboard) {
                Send(input);
                continue;
            }
            const auto& key = input.packet.keyboard;
            std::cout << "Keyboard " << input.DeviceID.endpoint << '/' << input.DeviceID.unit_id
                      << " scan=" << key.make_code << ((key.flags & 1) ? " up" : " down") << '\n';
        }
        if (stop) return 0;
    }
} catch (const std::exception& error) {
    std::cerr << error.what() << '\n';
    return 1;
}
