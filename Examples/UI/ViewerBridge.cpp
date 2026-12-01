#include "ViewerDecoder.h"
#include "PublicationCadence.h"
#include <algorithm>
#include <condition_variable>
#include <cstring>
#include <cwchar>
#include <mutex>
#include <thread>

namespace {
using namespace InterceptorRead;

std::mutex lifecycleLock, snapshotLock;
std::condition_variable lifecycleChanged;
std::thread worker;
bool stopping = false, notificationPending = false;
HANDLE stopEvent = nullptr, changeEvent = nullptr;
VIEWER_SNAPSHOT snapshot{sizeof(VIEWER_SNAPSHOT), VIEWER_VERSION, ViewerStopped};
std::vector<VIEWER_DEVICE> published;

void NotifyLocked() {
    ++snapshot.revision;
    if (!notificationPending) {
        notificationPending = true;
        if (changeEvent) SetEvent(changeEvent);
    }
}

void Status(uint32_t status, DWORD error = ERROR_SUCCESS) {
    std::lock_guard<std::mutex> lock(snapshotLock);
    snapshot.status = status;
    snapshot.win32Error = error;
    NotifyLocked();
}

DWORD ExceptionCode() noexcept {
    try { throw; }
    catch (const std::system_error& error) { return static_cast<DWORD>(error.code().value()); }
    catch (const std::bad_alloc&) { return ERROR_NOT_ENOUGH_MEMORY; }
    catch (...) { return ERROR_GEN_FAILURE; }
}

struct Device {
    DeviceId id;
    VIEWER_DEVICE state{};
};

auto Find(std::vector<Device>& devices, const DeviceId& id) {
    return std::find_if(devices.begin(), devices.end(), [&](const Device& device) { return device.id == id; });
}

bool Refresh(detail::QueueConnection& connection, uint8_t mask, std::vector<Device>& devices) {
    const auto ids = detail::ListDevices(connection);
    const auto visible = [mask](const DeviceId& id) { return (mask & static_cast<uint32_t>(id.type)) != 0; };
    const auto oldSize = devices.size();
    devices.erase(std::remove_if(devices.begin(), devices.end(), [&](const Device& device) {
        return std::find(ids.begin(), ids.end(), device.id) == ids.end();
    }), devices.end());
    bool changed = oldSize != devices.size();
    for (const auto& id : ids) {
        if (!visible(id) || Find(devices, id) != devices.end()) continue;
        Device device{id};
        auto& info = device.state.info;
        info.id = id.endpoint;
        info.type = static_cast<uint32_t>(id.type);
        info.unit = id.unit_id;
        swprintf_s(info.name, L"%ls · unit %u", id.type == DeviceType::Keyboard ? L"Keyboard" : L"Mouse",
                   static_cast<unsigned>(id.unit_id));
        devices.push_back(device);
        changed = true;
    }
    return changed;
}

void Publish(const std::vector<Device>& devices, uint64_t received, uint64_t forwarded) {
    std::lock_guard<std::mutex> lock(snapshotLock);
    published.clear();
    for (const auto& device : devices) published.push_back(device.state);
    snapshot.deviceCount = static_cast<uint32_t>(published.size());
    snapshot.received = received;
    snapshot.forwarded = forwarded;
    snapshot.status = published.empty() ? ViewerNoDevices : ViewerRunning;
    NotifyLocked();
}

void Run(uint8_t mask) noexcept {
    try {
        detail::QueueConnection connection;
        std::vector<Device> devices;
        Viewer::PublicationCadence cadence;
        uint64_t received = 0, forwarded = 0, refresh = 0, sequence = 0;
        Publish(devices, received, forwarded);
        while (WaitForSingleObject(stopEvent, 0) != WAIT_OBJECT_0) {
            const auto time = GetTickCount64();
            if (time >= refresh) {
                if (Refresh(connection, mask, devices)) cadence.Changed();
                refresh = time + 250;
            }
            std::vector<Input> inputs;
            try {
                inputs = detail::Receive(connection, (std::min)(DWORD{50}, static_cast<DWORD>(cadence.Wait(time))));
            } catch (const std::system_error& error) {
                if (error.code().value() == ERROR_MORE_DATA) continue;
                throw;
            }
            // Forward first so drawing and enumeration never delay the current batch.
            for (const auto& input : inputs) {
                ++received;
                try {
                    detail::Send(connection, input);
                    ++forwarded;
                } catch (const std::system_error& error) {
                    if (error.code().value() != ERROR_DEVICE_NOT_CONNECTED) throw;
                }
            }
            if (!inputs.empty()) {
                const bool newDevice = std::any_of(inputs.begin(), inputs.end(), [&](const Input& input) {
                    return (mask & static_cast<uint32_t>(input.DeviceID.type)) && Find(devices, input.DeviceID) == devices.end();
                });
                if (newDevice && Refresh(connection, mask, devices)) cadence.Changed();
                for (const auto& input : inputs) {
                    auto source = Find(devices, input.DeviceID);
                    if (source != devices.end()) Viewer::UpdateState(input, ++sequence, source->state);
                }
                cadence.Changed();
            }
            const auto now = GetTickCount64();
            if (cadence.Due(now)) {
                Publish(devices, received, forwarded);
                cadence.Committed(now);
            }
        }
    } catch (...) {
        const auto error = ExceptionCode();
        const auto status = error == ERROR_FILE_NOT_FOUND ? ViewerDriverMissing :
                            error == 7054 ? ViewerActivationRequired : ViewerError;
        Status(status, error);
    }
}
}

DWORD __cdecl Viewer_Start(uint8_t mask,uint8_t controllers,HANDLE event) noexcept {
    if(!mask||(mask&~IC_NATIVE_READ_BOTH)||controllers||!event||event==INVALID_HANDLE_VALUE)
        return ERROR_INVALID_PARAMETER;
    try{
        std::lock_guard<std::mutex> lifecycle(lifecycleLock);
        if(stopping || worker.joinable())return ERROR_BUSY;
        HANDLE duplicated=nullptr;
        if(!DuplicateHandle(GetCurrentProcess(),event,GetCurrentProcess(),&duplicated,EVENT_MODIFY_STATE,FALSE,0))return GetLastError();
        if(!ResetEvent(duplicated)){const auto error=GetLastError();CloseHandle(duplicated);return error;}
        const auto stop=CreateEventW(nullptr,TRUE,FALSE,nullptr);
        if(!stop){const auto error=GetLastError();CloseHandle(duplicated);return error;}
        stopEvent=stop;
        {std::lock_guard<std::mutex> lock(snapshotLock);
            changeEvent=duplicated;published.clear();snapshot={};snapshot.size=sizeof(snapshot);snapshot.version=VIEWER_VERSION;
            snapshot.status=ViewerStarting;snapshot.mask=mask;snapshot.controllers=controllers;notificationPending=false;NotifyLocked();
        }
        try{worker=std::thread(Run,mask);}
        catch(...){const auto error=ExceptionCode();Status(ViewerError,error);
            {std::lock_guard<std::mutex> lock(snapshotLock);CloseHandle(changeEvent);changeEvent=nullptr;}
            CloseHandle(stopEvent);stopEvent=nullptr;return error;
        }
        return ERROR_SUCCESS;
    }catch(...){return ExceptionCode();}
}
void __cdecl Viewer_Stop() noexcept {
    try{
        std::thread joining;
        {std::unique_lock<std::mutex> lock(lifecycleLock);lifecycleChanged.wait(lock,[]{return !stopping;});
            stopping=true;if(stopEvent)SetEvent(stopEvent);joining=std::move(worker);
        }
        // No lifecycle/snapshot lock is held while waiting for SDK cleanup.
        if(joining.joinable())joining.join();
        {std::lock_guard<std::mutex> lock(snapshotLock);
            snapshot.status=ViewerStopped;snapshot.deviceCount=0;published.clear();NotifyLocked();
            if(changeEvent){CloseHandle(changeEvent);changeEvent=nullptr;}
        }
        {std::lock_guard<std::mutex> lock(lifecycleLock);
            if(stopEvent){CloseHandle(stopEvent);stopEvent=nullptr;}stopping=false;
        }
        lifecycleChanged.notify_all();
    }catch(...){/* C ABI; no exceptions escape. Process teardown still closes context. */}
}
DWORD __cdecl Viewer_ReadSnapshot(VIEWER_SNAPSHOT* header,VIEWER_DEVICE* devices,uint32_t capacity,uint32_t* required) noexcept {
    if(!header || !required || (capacity&&!devices) || header->size!=sizeof(VIEWER_SNAPSHOT) || header->version!=VIEWER_VERSION)
        return ERROR_INVALID_PARAMETER;
    try{
        std::lock_guard<std::mutex> lock(snapshotLock);*header=snapshot;*required=static_cast<uint32_t>(published.size());
        if(capacity<published.size())return ERROR_INSUFFICIENT_BUFFER;
        if(!published.empty())memcpy(devices,published.data(),published.size()*sizeof(VIEWER_DEVICE));
        notificationPending=false;return ERROR_SUCCESS;
    }catch(...){return ExceptionCode();}
}
