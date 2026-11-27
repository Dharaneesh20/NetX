#include "Driver.h"

EVT_WDF_DRIVER_UNLOAD NetxEvtDriverUnload;
EVT_WDF_IO_QUEUE_IO_DEVICE_CONTROL NetxEvtIoDeviceControl;

NTSTATUS DriverEntry(
    _In_ PDRIVER_OBJECT DriverObject,
    _In_ PUNICODE_STRING RegistryPath)
{
    WDF_DRIVER_CONFIG config;
    WDF_DRIVER_CONFIG_INIT(&config, WDF_NO_EVENT_CALLBACK);
    config.DriverInitFlags = WdfDriverInitNonPnpDriver;
    config.EvtDriverUnload = NetxEvtDriverUnload;

    WDFDRIVER driver;
    NTSTATUS status = WdfDriverCreate(DriverObject, RegistryPath, WDF_NO_OBJECT_ATTRIBUTES, &config, &driver);
    if (!NT_SUCCESS(status))
        return status;

    PWDFDEVICE_INIT devInit = WdfControlDeviceInitAllocate(driver, &SDDL_DEVOBJ_SYS_ALL_ADM_ALL);
    if (devInit == NULL)
        return STATUS_INSUFFICIENT_RESOURCES;

    UNICODE_STRING devName, symLink;
    RtlInitUnicodeString(&devName, NETX_DEVICE_NAME);
    RtlInitUnicodeString(&symLink, NETX_SYMLINK_NAME);

    status = WdfDeviceInitAssignName(devInit, &devName);
    if (!NT_SUCCESS(status))
    {
        WdfDeviceInitFree(devInit);
        return status;
    }

    WDFDEVICE device;
    status = WdfDeviceCreate(&devInit, WDF_NO_OBJECT_ATTRIBUTES, &device);
    if (!NT_SUCCESS(status))
        return status;

    status = WdfDeviceCreateSymbolicLink(device, &symLink);
    if (!NT_SUCCESS(status))
        return status;

    WDF_IO_QUEUE_CONFIG queueConfig;
    WDF_IO_QUEUE_CONFIG_INIT_DEFAULT_QUEUE(&queueConfig, WdfIoQueueDispatchSequential);
    queueConfig.EvtIoDeviceControl = NetxEvtIoDeviceControl;

    WDFQUEUE queue;
    status = WdfIoQueueCreate(device, &queueConfig, WDF_NO_OBJECT_ATTRIBUTES, &queue);
    if (!NT_SUCCESS(status))
        return status;

    status = NetxRegisterCallouts(WdfDeviceWdmGetDeviceObject(device));
    if (!NT_SUCCESS(status))
        return status;

    WdfControlFinishInitializing(device);
    return STATUS_SUCCESS;
}

VOID NetxEvtIoDeviceControl(
    _In_ WDFQUEUE Queue,
    _In_ WDFREQUEST Request,
    _In_ size_t OutputBufferLength,
    _In_ size_t InputBufferLength,
    _In_ ULONG IoControlCode)
{
    UNREFERENCED_PARAMETER(Queue);
    UNREFERENCED_PARAMETER(OutputBufferLength);

    NTSTATUS status = STATUS_INVALID_DEVICE_REQUEST;
    if (IoControlCode == IOCTL_NETX_SET_RULE && InputBufferLength >= sizeof(NETX_DRIVER_RULE))
    {
        PNETX_DRIVER_RULE rule = NULL;
        status = WdfRequestRetrieveInputBuffer(Request, sizeof(NETX_DRIVER_RULE), (PVOID*)&rule, NULL);
        if (NT_SUCCESS(status) && rule != NULL)
            status = NetxSetRule(rule);
    }
    else if (IoControlCode == IOCTL_NETX_CLEAR_RULES)
    {
        NetxClearRules();
        status = STATUS_SUCCESS;
    }

    WdfRequestComplete(Request, status);
}

VOID NetxEvtDriverUnload(_In_ WDFDRIVER Driver)
{
    UNREFERENCED_PARAMETER(Driver);
    NetxClearRules();
    NetxUnregisterCallouts();
}
