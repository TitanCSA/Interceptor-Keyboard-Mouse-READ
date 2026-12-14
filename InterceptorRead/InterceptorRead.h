#pragma once

#include <Windows.h>
#include <cstdint>
#include <vector>

namespace InterceptorRead {

enum class DeviceType : std::uint32_t { Keyboard = 1, Mouse = 2 };

struct DeviceId {
    std::uint32_t endpoint{};
    DeviceType type{};
    std::uint16_t unit_id{};

    constexpr bool operator==(const DeviceId& other) const noexcept {
        return endpoint == other.endpoint && type == other.type && unit_id == other.unit_id;
    }
};

struct KeyboardPacket {
    std::uint16_t unit_id, make_code, flags, reserved;
    std::uint32_t extra_information;
};

struct MousePacket {
    std::uint16_t unit_id, flags, button_flags, button_data;
    std::uint32_t raw_buttons;
    std::int32_t x, y;
    std::uint32_t extra_information;
};

union Packet {
    KeyboardPacket keyboard;
    MousePacket mouse;
};

struct Input {
    DeviceId DeviceID{};
    Packet packet{};
};

// The first input operation opens capture. The driver owns the queue.
// If the watchdog ends a stalled session, Receive returns an empty batch.
// Call Receive again for a new session. Never replay a batch after Send fails.
std::vector<Input> Receive(DWORD timeout = INFINITE);
void Send(const Input& input);
std::vector<DeviceId> ListDevices();

// Release capture. A pending Receive reports ERROR_OPERATION_ABORTED.
void Close();

} // namespace InterceptorRead
