#include "InterceptorRead.h"

#include <winioctl.h>
#include <algorithm>
#include <cstddef>
#include <memory>
#include <mutex>
#include <system_error>

namespace InterceptorRead {
namespace {

constexpr wchar_t Endpoint[] = L"\\\\.\\InterceptorKeyboardMouseNativeRead";
constexpr DWORD Capacity = 16384;
constexpr DWORD MaxDevices = 64;
constexpr DWORD Control(DWORD function) {
    return CTL_CODE(0x8349u, function, METHOD_BUFFERED, FILE_READ_DATA | FILE_WRITE_DATA);
}

struct OpenRequest {
    std::uint32_t version, mask;
    std::uint64_t event;
};

struct WireDevice {
    std::uint32_t endpoint, type;
    std::uint16_t unit, reserved;
};

struct WireInput {
    WireDevice device;
    Packet packet;
};

struct WireDeviceList {
    std::uint32_t count;
    WireDevice entries[MaxDevices];
};

static_assert(sizeof(OpenRequest) == 16);
static_assert(sizeof(KeyboardPacket) == 12 && sizeof(MousePacket) == 24);
static_assert(sizeof(WireDevice) == 12 && sizeof(WireDeviceList) == 772);
static_assert(sizeof(Input) == sizeof(WireInput));
static_assert(offsetof(Input, packet) == offsetof(WireInput, packet));
static_assert(offsetof(DeviceId, type) == offsetof(WireDevice, type));
static_assert(offsetof(DeviceId, unit_id) == offsetof(WireDevice, unit));

struct Handle {
    HANDLE value{};
    ~Handle() { if (value && value != INVALID_HANDLE_VALUE) CloseHandle(value); }
    Handle() = default;
    Handle(const Handle&) = delete;
    Handle& operator=(const Handle&) = delete;
};

[[noreturn]] void Fail(const char* operation, DWORD error = GetLastError()) {
    throw std::system_error(static_cast<int>(error), std::system_category(), operation);
}

struct Connection {
    Handle ready, stopped, device;

    Connection() {
        ready.value = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        if (!ready.value) Fail("Create READ notification");
        stopped.value = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        if (!stopped.value) Fail("Create READ stop notification");
        device.value = CreateFileW(Endpoint, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
                                   nullptr, OPEN_EXISTING, 0, nullptr);
        if (device.value == INVALID_HANDLE_VALUE) Fail("Open READ filter");
        OpenRequest request{1, 0x20000003u, reinterpret_cast<std::uintptr_t>(ready.value)};
        DWORD bytes = 0;
        if (!DeviceIoControl(device.value, Control(0xCA0), &request, sizeof(request), nullptr, 0, &bytes, nullptr))
            Fail("Open the kernel READ queue");
    }
};

std::mutex connectionLock;
std::shared_ptr<Connection> active;
bool needsRead = false;

// Retire only the connection that failed. A concurrent Close or a new
// session must never be undone by a late completion on the old handle.
bool Retire(const std::shared_ptr<Connection>& current, DWORD error) {
    const bool timeout = error == ERROR_SEM_TIMEOUT || error == ERROR_TIMEOUT;
    if (!timeout && error != ERROR_MORE_DATA && error != ERROR_NOT_READY &&
        error != ERROR_INVALID_HANDLE) return false;
    std::lock_guard<std::mutex> lock(connectionLock);
    if (active == current) {
        active.reset();
        needsRead = true;
    }
    return timeout;
}

std::shared_ptr<Connection> GetConnection(bool sending = false) {
    std::lock_guard<std::mutex> lock(connectionLock);
    if (sending && needsRead)
        throw std::system_error(ERROR_NOT_READY, std::system_category(), "Refresh READ session before sending");
    if (!active) active = std::make_shared<Connection>();
    needsRead = false;
    return active;
}

} // namespace

std::vector<Input> Receive(DWORD timeout) {
    const auto connection = GetConnection();
    const HANDLE events[]{connection->stopped.value, connection->ready.value};
    const ULONGLONG started = timeout == INFINITE ? 0 : GetTickCount64();
    DWORD remaining = timeout;
    std::vector<Input> inputs;

    for (;;) {
        switch (WaitForMultipleObjects(2, events, FALSE, remaining)) {
        case WAIT_TIMEOUT: return {};
        case WAIT_OBJECT_0: Fail("READ capture closed", ERROR_OPERATION_ABORTED);
        case WAIT_OBJECT_0 + 1: break;
        default: Fail("Wait for queued READ");
        }

        if (inputs.empty()) inputs.resize(128);
        const auto capacity = static_cast<DWORD>(inputs.size() * sizeof(Input));
        DWORD bytes = 0;
        if (DeviceIoControl(connection->device.value, Control(0xCA8), nullptr, 0,
                            inputs.data(), capacity, &bytes, nullptr)) {
            if (!bytes || bytes > capacity || bytes % sizeof(Input))
                Fail("Invalid queued READ input array", ERROR_INVALID_DATA);
            inputs.resize(bytes / sizeof(Input));
            return inputs;
        }
        const DWORD error = GetLastError();
        if (WaitForSingleObject(connection->stopped.value, 0) == WAIT_OBJECT_0)
            Fail("READ capture closed", ERROR_OPERATION_ABORTED);
        if (Retire(connection, error)) return {};
        if (error == ERROR_INSUFFICIENT_BUFFER && inputs.size() < Capacity) {
            inputs.resize((std::min)(inputs.size() * 2, static_cast<std::size_t>(Capacity)));
            continue;
        }
        if (error == ERROR_MORE_DATA) Fail("READ queue full; excess inputs passed through", error);
        if (error != ERROR_NO_MORE_ITEMS) Fail("Drain queued READ", error);
        if (timeout != INFINITE) {
            const auto elapsed = GetTickCount64() - started;
            if (elapsed >= timeout) return {};
            remaining = timeout - static_cast<DWORD>(elapsed);
        }
    }
}

void Send(const Input& input) {
    const auto connection = GetConnection(true);
    const auto& id = input.DeviceID;
    WireInput wire{{id.endpoint, static_cast<std::uint32_t>(id.type), id.unit_id, 0}, input.packet};
    DWORD bytes = 0;
    if (!DeviceIoControl(connection->device.value, Control(0xCA9), &wire, sizeof(wire),
                         nullptr, 0, &bytes, nullptr)) {
        const DWORD error = GetLastError();
        Retire(connection, error);
        Fail("Send queued READ input", error);
    }
}

std::vector<DeviceId> ListDevices() {
    const auto connection = GetConnection();
    WireDeviceList list{};
    DWORD bytes = 0;
    if (!DeviceIoControl(connection->device.value, Control(0xCA7), nullptr, 0,
                         &list, sizeof(list), &bytes, nullptr)) {
        const DWORD error = GetLastError();
        Retire(connection, error);
        Fail("List READ devices", error);
    }
    if (bytes != sizeof(list) || list.count > MaxDevices)
        Fail("Invalid READ device list", ERROR_INVALID_DATA);

    std::vector<DeviceId> devices;
    devices.reserve(list.count);
    for (std::uint32_t i = 0; i < list.count; ++i) {
        const auto& entry = list.entries[i];
        devices.push_back({entry.endpoint, static_cast<DeviceType>(entry.type), entry.unit});
    }
    return devices;
}

void Close() {
    std::lock_guard<std::mutex> lock(connectionLock);
    needsRead = false;
    if (!active) return;

    if (!SetEvent(active->stopped.value)) Fail("Signal READ capture stop");
    auto closing = std::move(active);
    DWORD bytes = 0;
    if (!DeviceIoControl(closing->device.value, Control(0xCA3), nullptr, 0, nullptr, 0, &bytes, nullptr)) {
        const DWORD error = GetLastError();
        if (error != ERROR_NOT_READY && error != ERROR_DEVICE_NOT_CONNECTED && error != ERROR_INVALID_HANDLE)
            Fail("Close kernel READ capture", error);
    }
}

} // namespace InterceptorRead
