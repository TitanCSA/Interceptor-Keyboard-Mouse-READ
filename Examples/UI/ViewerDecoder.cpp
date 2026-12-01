#include "ViewerDecoder.h"

namespace Viewer {
void UpdateState(const InterceptorRead::Input& input, uint64_t sequence, VIEWER_DEVICE& state) noexcept {
    state.sequence = sequence;
    state.timestamp = GetTickCount64();
    ++state.inputCount;
    state.stateFlags |= ViewerHasInput;
    if (input.DeviceID.type == InterceptorRead::DeviceType::Keyboard) {
        const auto& key = input.packet.keyboard;
        const unsigned prefix = key.flags & 0x0006;
        if (key.make_code >= 256 || prefix == 6) {
            state.stateFlags |= ViewerDecodeError;
            state.decodeError = ERROR_INVALID_DATA;
            return;
        }
        const unsigned index = key.make_code + (prefix == 4 ? 512u : prefix == 2 ? 256u : 0u);
        const auto bit = static_cast<uint8_t>(1u << (index % 8));
        if (key.flags & 1) state.keys[index / 8] &= static_cast<uint8_t>(~bit);
        else state.keys[index / 8] |= bit;
        return;
    }

    const auto& mouse = input.packet.mouse;
    for (unsigned i = 0; i < 5; ++i) {
        if (mouse.button_flags & (1u << (i * 2))) state.mouseButtons |= 1u << i;
        if (mouse.button_flags & (2u << (i * 2))) state.mouseButtons &= ~(1u << i);
    }
    state.mouseX = mouse.x;
    state.mouseY = mouse.y;
    state.mouseFlags = mouse.flags;
    const auto delta = static_cast<int16_t>(mouse.button_data);
    state.wheel = (mouse.button_flags & 0x0400) ? delta : 0;
    state.horizontalWheel = (mouse.button_flags & 0x0800) ? delta : 0;
}
}
