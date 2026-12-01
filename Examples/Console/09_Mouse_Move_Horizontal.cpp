#include "InterceptorRead.h"
#include <algorithm>
#include <iostream>
#include <stdexcept>
#include <charconv>
#include <string>

int main() try {
    using namespace InterceptorRead;
    const auto console = GetStdHandle(STD_INPUT_HANDLE);
    DWORD previousMode = 0;
    if (!GetConsoleMode(console, &previousMode)) throw std::runtime_error("Open an interactive console.");
    struct RestoreMode {
        HANDLE console;
        DWORD mode;
        ~RestoreMode() { SetConsoleMode(console, mode); }
    } restore{console, previousMode};
    if (!SetConsoleMode(console, ENABLE_PROCESSED_INPUT | ENABLE_EXTENDED_FLAGS))
        throw std::runtime_error("Could not configure console input.");

    std::cout << "Enter relative horizontal mouse counts, or q to quit. Move the target mouse if it has not appeared yet.\nX > " << std::flush;
    std::string number;
    bool tooLong = false;
    for (;;) {
        for (const auto& input : Receive(20)) Send(input);

        DWORD pending = 0;
        if (!GetNumberOfConsoleInputEvents(console, &pending)) throw std::runtime_error("Cannot read console input.");
        if (!pending) continue;
        INPUT_RECORD event{};
        DWORD read = 0;
        if (!ReadConsoleInputW(console, &event, 1, &read)) throw std::runtime_error("Cannot read a console event.");
        if (!read || event.EventType != KEY_EVENT || !event.Event.KeyEvent.bKeyDown) continue;
        const auto& key = event.Event.KeyEvent;
        if (key.wVirtualKeyCode == VK_ESCAPE) return 0;
        for (WORD repeat = 0; repeat < key.wRepeatCount; ++repeat) {
            const auto ch = key.uChar.UnicodeChar;
            if (ch == L'\r') {
                if (number == "q" || number == "Q") return 0;
                const char* first = number.data();
                const char* last = first + number.size();
                if (first != last && *first == '+') ++first;
                std::int32_t delta{};
                const auto parsed = std::from_chars(first, last, delta);
                if (tooLong || first == last || parsed.ec != std::errc{} || parsed.ptr != last ||
                    (number.front() == '+' && *first == '-')) {
                    std::cout << "\nEnter a signed 32-bit whole number.\n";
                } else {
                    const auto devices = ListDevices();
                    const auto destination = std::find_if(devices.begin(), devices.end(),
                        [](const auto& device) { return device.type == DeviceType::Mouse; });
                    if (destination == devices.end()) {
                        std::cout << "\nNo mouse is available. Move a connected mouse and try again.\n";
                    } else {
                        Input movement{};
                        movement.DeviceID = *destination;
                        movement.packet.mouse.x = delta;
                        Send(movement);
                    }
                }
                number.clear();
                tooLong = false;
                std::cout << "\nX > " << std::flush;
            } else if (ch == L'\b' && !number.empty()) {
                number.pop_back();
                std::cout << "\b \b" << std::flush;
            } else if (ch >= L' ' && ch <= L'~') {
                if (number.size() == 32) tooLong = true;
                else {
                    number += static_cast<char>(ch);
                    std::cout << static_cast<char>(ch) << std::flush;
                }
            }
        }
    }
} catch (const std::exception& error) {
    std::cerr << error.what() << '\n';
    return 1;
}
