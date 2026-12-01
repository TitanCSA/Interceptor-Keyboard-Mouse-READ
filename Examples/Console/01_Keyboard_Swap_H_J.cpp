#include "InterceptorRead.h"
#include <iostream>

int main() try {
    using namespace InterceptorRead;
    std::cout << "Swap H and J, including presses and releases.\n" << std::flush;
    for (;;) {
        for (auto input : Receive()) {
            if (input.DeviceID.type == DeviceType::Keyboard) {
                auto& key = input.packet.keyboard;
                if (!(key.flags & 0x0006)) { // E0 and E1 prefixes
                    if (key.make_code == 0x23) key.make_code = 0x24;
                    else if (key.make_code == 0x24) key.make_code = 0x23;
                }
            }
            Send(input);
        }
    }
} catch (const std::exception& error) {
    std::cerr << error.what() << '\n';
    return 1;
}
