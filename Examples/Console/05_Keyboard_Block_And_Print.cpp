#include "ReadExampleSupport.h"

int main() {
    using namespace ReadExample;
    return Run("Print and consume keyboard inputs. Press Escape to stop.", [](Input& input) {
        if (IsEscape(input)) return Action::Stop;
        if (input.DeviceID.type != DeviceType::Keyboard) return Action::Forward;
        const auto& key = input.packet.keyboard;
        std::cout << "Keyboard " << input.DeviceID.endpoint << '/' << input.DeviceID.unit_id
                  << " scan=" << key.make_code << ((key.flags & KeyUp) ? " up" : " down") << '\n';
        return Action::Drop;
    });
}
