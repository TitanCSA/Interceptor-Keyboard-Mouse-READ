#pragma once

#include <Windows.h>
#include <algorithm>
#include <system_error>
#include <vector>
#include "../Shared/NativeRead.h"
#include "../Shared/Product.h"

namespace InterceptorRead {

enum class DeviceType : uint32_t {
    Keyboard = IC_NATIVE_READ_KEYBOARD,
    Mouse = IC_NATIVE_READ_MOUSE
};

struct DeviceId {
    uint32_t endpoint{};
    DeviceType type{};
    uint16_t unit_id{};

    constexpr bool operator==(const DeviceId& other) const noexcept {
        return endpoint == other.endpoint && type == other.type && unit_id == other.unit_id;
    }
};

struct Input {
    DeviceId DeviceID{};
    IC_NATIVE_READ_PACKET packet{};
};

static_assert(sizeof(Input) == sizeof(IC_NATIVE_READ_INPUT));
static_assert(offsetof(Input, packet) == offsetof(IC_NATIVE_READ_INPUT, packet));
static_assert(offsetof(DeviceId, type) == offsetof(IC_NATIVE_READ_DEVICE, type));
static_assert(offsetof(DeviceId, unit_id) == offsetof(IC_NATIVE_READ_DEVICE, unit_id));

namespace detail {

struct Handle {
    HANDLE value;
    ~Handle() { if (value && value != INVALID_HANDLE_VALUE) CloseHandle(value); }
};

struct QueueConnection {
    Handle ready{CreateEventW(nullptr, TRUE, FALSE, nullptr)};
    Handle device{INVALID_HANDLE_VALUE};

    QueueConnection() {
        if (!ready.value) Fail("Create READ notification event");
        device.value = CreateFileW(L"\\\\.\\" IC_PRODUCT_SERVICE L"NativeRead", GENERIC_READ | GENERIC_WRITE,
                                   FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_EXISTING, 0, nullptr);
        if (device.value == INVALID_HANDLE_VALUE) Fail("Open native READ filter");
        IC_NATIVE_READ_OPEN_REQUEST request{IC_NATIVE_READ_VERSION, IC_NATIVE_READ_BOTH | IC_NATIVE_READ_QUEUED,
                                           reinterpret_cast<uintptr_t>(ready.value)};
        DWORD bytes;
        if (!DeviceIoControl(device.value, IC_NATIVE_READ_OPEN, &request, sizeof(request),
                             nullptr, 0, &bytes, nullptr)) Fail("Open the kernel READ queue");
    }
    QueueConnection(const QueueConnection&) = delete;
    QueueConnection& operator=(const QueueConnection&) = delete;

    [[noreturn]] static void Fail(const char* operation) {
        throw std::system_error(static_cast<int>(GetLastError()), std::system_category(), operation);
    }
};

inline QueueConnection& Connection() {
    static QueueConnection connection;
    return connection;
}

inline std::vector<Input> Receive(QueueConnection& connection, DWORD timeout) {
    const ULONGLONG started = timeout == INFINITE ? 0 : GetTickCount64();
    DWORD remaining = timeout;
    std::vector<Input> inputs;
    for (;;) {
        switch (WaitForSingleObject(connection.ready.value, remaining)) {
        case WAIT_TIMEOUT: return {};
        case WAIT_OBJECT_0: break;
        default: detail::QueueConnection::Fail("Wait for queued READ");
        }
        if (inputs.empty()) inputs.resize(IC_NATIVE_READ_PACKETS);
        const auto capacity = static_cast<DWORD>(inputs.size() * sizeof(Input));
        DWORD bytes;
        if (DeviceIoControl(connection.device.value, IC_NATIVE_READ_DRAIN, nullptr, 0,
                            inputs.data(), capacity, &bytes, nullptr)) {
            if (!bytes || bytes > capacity || bytes % sizeof(Input))
                throw std::system_error(ERROR_INVALID_DATA, std::system_category(), "Invalid queued READ input array");
            inputs.resize(bytes / sizeof(Input));
            return inputs;
        }
        const DWORD error = GetLastError();
        if (error == ERROR_INSUFFICIENT_BUFFER && inputs.size() < IC_NATIVE_READ_QUEUE_PACKETS) {
            inputs.resize((std::min)(inputs.size() * 2, static_cast<std::size_t>(IC_NATIVE_READ_QUEUE_PACKETS)));
            continue;
        }
        if (error == ERROR_MORE_DATA) detail::QueueConnection::Fail("READ queue full; excess inputs were passed through");
        if (error != ERROR_NO_MORE_ITEMS) detail::QueueConnection::Fail("Drain queued READ inputs");
        if (timeout != INFINITE) {
            const auto elapsed = GetTickCount64() - started;
            if (elapsed >= timeout) return {};
            remaining = timeout - static_cast<DWORD>(elapsed);
        }
    }
}

} // namespace detail

inline std::vector<Input> Receive(DWORD timeout = INFINITE) {
    return detail::Receive(detail::Connection(), timeout);
}

} // namespace InterceptorRead
