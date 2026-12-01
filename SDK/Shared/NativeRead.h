#pragma once
#include <stddef.h>

// Wire ABI for transactions on an existing Windows class read.
#ifndef _KERNEL_MODE
#include <stdint.h>
#include <winioctl.h>
#endif

#define IC_NATIVE_READ_VERSION 1u
#define IC_NATIVE_READ_PACKETS 128u
#define IC_NATIVE_READ_KEYBOARD 1u
#define IC_NATIVE_READ_MOUSE 2u
#define IC_NATIVE_READ_BOTH 3u
#define IC_NATIVE_READ_SINGLE_SOURCE 0x80000000u
#define IC_NATIVE_READ_COMPACT 0x40000000u
#define IC_NATIVE_READ_QUEUED 0x20000000u
#define IC_NATIVE_READ_IOCTL(n) CTL_CODE(0x8349u,n,METHOD_BUFFERED,FILE_READ_DATA|FILE_WRITE_DATA)
#define IC_NATIVE_READ_OPEN IC_NATIVE_READ_IOCTL(0xCA0)
#define IC_NATIVE_READ_NEXT IC_NATIVE_READ_IOCTL(0xCA1)
#define IC_NATIVE_READ_REPLY IC_NATIVE_READ_IOCTL(0xCA2)
#define IC_NATIVE_READ_CLOSE IC_NATIVE_READ_IOCTL(0xCA3)
#define IC_NATIVE_READ_RECEIVE IC_NATIVE_READ_IOCTL(0xCA4)
#define IC_NATIVE_READ_SEND IC_NATIVE_READ_IOCTL(0xCA5)
#define IC_NATIVE_READ_DEVICES IC_NATIVE_READ_IOCTL(0xCA6)
#define IC_NATIVE_READ_DEVICE_IDS IC_NATIVE_READ_IOCTL(0xCA7)
#define IC_NATIVE_READ_DRAIN IC_NATIVE_READ_IOCTL(0xCA8)
#define IC_NATIVE_READ_SEND_INPUT IC_NATIVE_READ_IOCTL(0xCA9)
#define IC_NATIVE_READ_QUEUE_PACKETS 16384u
#define IC_NATIVE_READ_MAX_DEVICES 64u
#define IC_NATIVE_READ_INSTANCE_SIZE 200u

typedef struct IC_NATIVE_READ_OPEN_REQUEST {
    uint32_t version;
    uint32_t mask;
    uint64_t event_handle;
} IC_NATIVE_READ_OPEN_REQUEST;

typedef struct IC_NATIVE_KEY_STROKE {
    uint16_t unit_id, make_code, flags, reserved;
    uint32_t extra_information;
} IC_NATIVE_KEY_STROKE;

typedef struct IC_NATIVE_MOUSE_STROKE {
    uint16_t unit_id, flags, button_flags, button_data;
    uint32_t raw_buttons;
    int32_t x, y;
    uint32_t extra_information;
} IC_NATIVE_MOUSE_STROKE;

typedef union IC_NATIVE_READ_PACKET {
    IC_NATIVE_KEY_STROKE keyboard;
    IC_NATIVE_MOUSE_STROKE mouse;
} IC_NATIVE_READ_PACKET;

typedef struct IC_NATIVE_READ_BATCH {
    uint32_t version;
    uint32_t type;
    uint32_t endpoint;
    uint32_t count;
    uint64_t ticket;
    IC_NATIVE_READ_PACKET packets[IC_NATIVE_READ_PACKETS];
} IC_NATIVE_READ_BATCH;

typedef struct IC_NATIVE_READ_DEVICE {
    uint32_t endpoint;
    uint32_t type;
    uint16_t unit_id;
    uint16_t reserved;
} IC_NATIVE_READ_DEVICE;

typedef struct IC_NATIVE_READ_INPUT {
    IC_NATIVE_READ_DEVICE device;
    IC_NATIVE_READ_PACKET packet;
} IC_NATIVE_READ_INPUT;

typedef struct IC_NATIVE_READ_SEND_REQUEST {
    IC_NATIVE_READ_DEVICE device;
    IC_NATIVE_READ_BATCH input;
} IC_NATIVE_READ_SEND_REQUEST;

#define IC_NATIVE_READ_BATCH_HEADER offsetof(IC_NATIVE_READ_BATCH, packets)
#define IC_NATIVE_READ_SEND_HEADER (offsetof(IC_NATIVE_READ_SEND_REQUEST, input) + IC_NATIVE_READ_BATCH_HEADER)

typedef struct IC_NATIVE_READ_DEVICE_INFO {
    IC_NATIVE_READ_DEVICE device;
    uint16_t instance[IC_NATIVE_READ_INSTANCE_SIZE];
} IC_NATIVE_READ_DEVICE_INFO;

typedef struct IC_NATIVE_READ_DEVICE_LIST {
    uint32_t count;
    IC_NATIVE_READ_DEVICE_INFO entries[IC_NATIVE_READ_MAX_DEVICES];
} IC_NATIVE_READ_DEVICE_LIST;

typedef struct IC_NATIVE_READ_DEVICE_ID_LIST {
    uint32_t count;
    IC_NATIVE_READ_DEVICE entries[IC_NATIVE_READ_MAX_DEVICES];
} IC_NATIVE_READ_DEVICE_ID_LIST;
