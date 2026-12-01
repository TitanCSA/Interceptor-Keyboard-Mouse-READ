#pragma once

#include "NativeReadClient.h"

namespace InterceptorRead {
namespace detail {

inline void Send(QueueConnection& connection, const Input& input) {
    const auto& id = input.DeviceID;
    IC_NATIVE_READ_INPUT wire{{id.endpoint, static_cast<uint32_t>(id.type), id.unit_id, 0}, input.packet};
    DWORD bytes;
    if (!DeviceIoControl(connection.device.value, IC_NATIVE_READ_SEND_INPUT, &wire, sizeof(wire),
                         nullptr, 0, &bytes, nullptr)) detail::QueueConnection::Fail("Send queued READ input");
}

inline std::vector<DeviceId> ListDevices(QueueConnection& connection) {
    IC_NATIVE_READ_DEVICE_ID_LIST list{};
    DWORD bytes;
    if (!DeviceIoControl(connection.device.value, IC_NATIVE_READ_DEVICE_IDS, nullptr, 0, &list, sizeof(list),
                         &bytes, nullptr)) detail::QueueConnection::Fail("List native READ devices");
    if (bytes != sizeof(list) || list.count > IC_NATIVE_READ_MAX_DEVICES)
        throw std::system_error(ERROR_INVALID_DATA, std::system_category(), "Invalid READ device list");
    std::vector<DeviceId> devices;
    devices.reserve(list.count);
    for (uint32_t i = 0; i < list.count; ++i) {
        const auto& device = list.entries[i];
        devices.push_back({device.endpoint, static_cast<DeviceType>(device.type), device.unit_id});
    }
    return devices;
}

} // namespace detail

inline void Send(const Input& input) {
    detail::Send(detail::Connection(), input);
}

inline std::vector<DeviceId> ListDevices() {
    return detail::ListDevices(detail::Connection());
}

} // namespace InterceptorRead
