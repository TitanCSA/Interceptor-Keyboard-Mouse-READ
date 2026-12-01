#include "ReadExampleSupport.h"
#include <limits>

int main() {
    using namespace ReadExample;
    return Run("Invert vertical mouse motion and forward the remaining fields.", [](Input& input) {
        if (input.DeviceID.type == DeviceType::Mouse) {
            auto& mouse = input.packet.mouse;
            if (mouse.flags & MouseAbsolute) mouse.y = 65535 - std::clamp(mouse.y, 0, 65535);
            else if (mouse.y == (std::numeric_limits<std::int32_t>::min)())
                mouse.y = (std::numeric_limits<std::int32_t>::max)();
            else mouse.y = -mouse.y;
        }
        return Action::Forward;
    });
}
