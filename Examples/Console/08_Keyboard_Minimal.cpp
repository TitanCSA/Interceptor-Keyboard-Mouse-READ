#include "InterceptorRead.h"
#include <iostream>
#include <system_error>

int main() try {
    using namespace InterceptorRead;
    std::cout << "Remap H to J. Close the process to release capture.\n";
    for (;;) {
        for (auto input : Receive()) {
            if (input.DeviceID.type == DeviceType::Keyboard) {
                auto& key = input.packet.keyboard;
                if (key.make_code == 0x23 && !(key.flags & 0x0006)) key.make_code = 0x24;
            }
            Send(input);
        }
    }
} catch (const std::system_error& error) {
    std::cerr << error.what() << '\n';
    return 1;
}
