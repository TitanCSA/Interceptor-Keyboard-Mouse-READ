#include "ReadExampleSupport.h"

int main() {
    using namespace ReadExample;
    return Run("Print and consume mouse inputs. Press Escape to stop.", [](Input& input) {
        if (IsEscape(input)) return Action::Stop;
        if (input.DeviceID.type != DeviceType::Mouse) return Action::Forward;
        const auto& mouse = input.packet.mouse;
        std::cout << "Mouse " << input.DeviceID.endpoint << '/' << input.DeviceID.unit_id
                  << " x=" << mouse.x << " y=" << mouse.y << " buttons=" << mouse.button_flags
                  << " data=" << mouse.button_data << '\n';
        return Action::Drop;
    });
}
