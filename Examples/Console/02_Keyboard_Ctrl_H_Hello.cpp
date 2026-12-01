#include "ReadExampleSupport.h"
#include <array>
#include <map>

int main() {
    using namespace ReadExample;
    using DeviceKey = std::pair<std::uint32_t, std::uint16_t>;
    using Scan = std::pair<std::uint16_t, std::uint16_t>;
    struct State {
        std::map<Scan, Input> modifiers;
        bool hDown = false, consumed = false;
    };
    std::map<DeviceKey, State> keyboards;
    return Run("Ctrl+H on one keyboard types hello using that keyboard.", [&](Input& input) {
        if (input.DeviceID.type != DeviceType::Keyboard) return Action::Forward;
        auto& state = keyboards[{input.DeviceID.endpoint, input.DeviceID.unit_id}];
        const auto key = input.packet.keyboard;
        const auto prefix = static_cast<std::uint16_t>(key.flags & (KeyE0 | KeyE1));
        const bool released = (key.flags & KeyUp) != 0;
        const bool control = key.make_code == 0x1D && !(prefix & KeyE1);
        const bool shift = !prefix && (key.make_code == 0x2A || key.make_code == 0x36);
        const bool other = key.make_code == 0x38 || (prefix == KeyE0 && (key.make_code == 0x5B || key.make_code == 0x5C));
        if (control || shift || other) {
            const Scan scan{key.make_code, prefix};
            if (released) state.modifiers.erase(scan);
            else state.modifiers[scan] = input;
        }
        if (prefix || key.make_code != 0x23) return Action::Forward;
        const bool repeat = state.hDown;
        state.hDown = !released;
        if (state.consumed) {
            if (released) state.consumed = false;
            return Action::Drop;
        }
        if (released || repeat) return Action::Forward;

        bool ctrlDown = false, otherDown = false;
        for (const auto& entry : state.modifiers) {
            const auto code = entry.first.first;
            ctrlDown |= code == 0x1D;
            otherDown |= code == 0x38 || code == 0x5B || code == 0x5C;
        }
        if (!ctrlDown || otherDown) return Action::Forward;

        for (const auto& entry : state.modifiers) {
            auto releasedModifier = entry.second;
            releasedModifier.packet.keyboard.flags |= KeyUp;
            Send(releasedModifier);
        }
        for (const auto scan : std::array<std::uint16_t, 5>{0x23, 0x12, 0x26, 0x26, 0x18}) {
            Input letter{};
            letter.DeviceID = input.DeviceID;
            letter.packet.keyboard.make_code = scan;
            Send(letter);
            letter.packet.keyboard.flags = KeyUp;
            Send(letter);
        }
        for (const auto& entry : state.modifiers) Send(entry.second);
        state.consumed = true;
        return Action::Drop;
    });
}
