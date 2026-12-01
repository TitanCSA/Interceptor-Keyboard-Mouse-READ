#pragma once

#include <system_error>
#include <algorithm>
#include "InterceptorRead.h"
#include <iostream>

namespace ReadExample {
using namespace InterceptorRead;
inline constexpr std::uint16_t KeyUp = 0x0001, KeyE0 = 0x0002, KeyE1 = 0x0004;
inline constexpr std::uint16_t MouseAbsolute = 0x0001;

enum class Action { Forward, Drop, Stop };

inline bool IsEscape(const Input& input) {
    return input.DeviceID.type == DeviceType::Keyboard &&
           input.packet.keyboard.make_code == 0x01 &&
           !(input.packet.keyboard.flags & (KeyUp | KeyE0 | KeyE1));
}

template<class Filter>
int Run(const char* description, Filter filter) {
    try {
        std::cout << description << "\nRun this example as administrator. Close the process to release capture.\n" << std::flush;
        for (;;) {
            bool stop = false;
            for (auto input : Receive()) {
                const auto action = stop ? Action::Forward : filter(input);
                if (action == Action::Forward) Send(input);
                if (action == Action::Stop) stop = true;
            }
            if (stop) return 0;
        }
    } catch (const std::exception& error) {
        std::cerr << error.what() << '\n';
        return 1;
    }
}
}
