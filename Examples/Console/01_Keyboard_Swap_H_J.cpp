#include "ReadExampleSupport.h"

int main() {
    using namespace ReadExample;
    return Run("Swap the H and J scan codes, including press and release.", [](Input& input) {
        if (input.DeviceID.type == DeviceType::Keyboard) {
            auto& key = input.packet.keyboard;
            if (!(key.flags & (KeyE0 | KeyE1))) {
                if (key.make_code == 0x23) key.make_code = 0x24;
                else if (key.make_code == 0x24) key.make_code = 0x23;
            }
        }
        return Action::Forward;
    });
}
