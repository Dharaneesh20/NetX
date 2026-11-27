#pragma once

#include <ntddk.h>
#include <wdf.h>
#include <fwpsk.h>
#include <fwpmk.h>
#include <ws2def.h>
#include <ws2ipdef.h>

#define NETX_DEVICE_NAME     L"\\Device\\NetxNetworkDriver"
#define NETX_SYMLINK_NAME    L"\\DosDevices\\NetxNetworkDriver"

// IOCTLs for NETX.Service (LocalSystem) -> NETX.NetworkDriver
#define FILE_DEVICE_NETX     0x8000
#define IOCTL_NETX_SET_RULE     CTL_CODE(FILE_DEVICE_NETX, 0x801, METHOD_BUFFERED, FILE_WRITE_ACCESS)
#define IOCTL_NETX_CLEAR_RULES  CTL_CODE(FILE_DEVICE_NETX, 0x802, METHOD_BUFFERED, FILE_WRITE_ACCESS)

// {8B4F7C12-3E21-4A90-B123-000000000010}
DEFINE_GUID(NETX_CALLOUT_BIND_REDIRECT_V4,
    0x8b4f7c12, 0x3e21, 0x4a90, 0xb1, 0x23, 0x00, 0x00, 0x00, 0x00, 0x00, 0x10);

// {8B4F7C12-3E21-4A90-B123-000000000011}
DEFINE_GUID(NETX_CALLOUT_BIND_REDIRECT_V6,
    0x8b4f7c12, 0x3e21, 0x4a90, 0xb1, 0x23, 0x00, 0x00, 0x00, 0x00, 0x00, 0x11);

typedef struct _NETX_DRIVER_RULE {
    UINT64 InterfaceLuid;
    UINT32 LocalIpv4;          // Network byte order
    UINT8  HasIpv4;
    UINT8  LocalIpv6[16];      // Network byte order
    UINT8  HasIpv6;
    UINT32 ProcessPathLength;  // In WCHARs
    WCHAR  ProcessPath[260];
} NETX_DRIVER_RULE, *PNETX_DRIVER_RULE;

NTSTATUS NetxRegisterCallouts(_In_ PDEVICE_OBJECT DeviceObject);
VOID NetxUnregisterCallouts(VOID);
NTSTATUS NetxSetRule(_In_ const NETX_DRIVER_RULE* Rule);
VOID NetxClearRules(VOID);
