#include "Driver.h"

static UINT32 g_CalloutIdV4 = 0;
static UINT32 g_CalloutIdV6 = 0;
static HANDLE g_RedirectHandle = NULL;
static KSPIN_LOCK g_RuleLock;

#define MAX_DRIVER_RULES 128
static NETX_DRIVER_RULE g_Rules[MAX_DRIVER_RULES];
static ULONG g_RuleCount = 0;

static BOOLEAN FindMatchingRule(
    _In_ const FWPS_INCOMING_METADATA_VALUES0* InMetaValues,
    _Out_ NETX_DRIVER_RULE* OutRule)
{
    if ((InMetaValues->currentMetadataValues & FWPS_METADATA_FIELD_PROCESS_PATH) == 0 ||
        InMetaValues->processPath == NULL ||
        InMetaValues->processPath->data == NULL)
    {
        return FALSE;
    }

    KLOCK_QUEUE_HANDLE lockHandle;
    KeAcquireInStackQueuedSpinLock(&g_RuleLock, &lockHandle);

    BOOLEAN found = FALSE;
    UNICODE_STRING procPath;
    procPath.Buffer = (PWCH)InMetaValues->processPath->data;
    procPath.Length = (USHORT)InMetaValues->processPath->size;
    procPath.MaximumLength = procPath.Length;

    for (ULONG i = 0; i < g_RuleCount; i++)
    {
        UNICODE_STRING rulePath;
        RtlInitUnicodeString(&rulePath, g_Rules[i].ProcessPath);
        if (RtlEqualUnicodeString(&procPath, &rulePath, TRUE))
        {
            *OutRule = g_Rules[i];
            found = TRUE;
            break;
        }
    }

    KeReleaseInStackQueuedSpinLock(&lockHandle);
    return found;
}

VOID NTAPI NetxBindRedirectClassifyV4(
    _In_ const FWPS_INCOMING_VALUES0* InFixedValues,
    _In_ const FWPS_INCOMING_METADATA_VALUES0* InMetaValues,
    _Inout_opt_ VOID* LayerData,
    _In_opt_ const VOID* ClassifyContext,
    _In_ const FWPS_FILTER1* Filter,
    _In_ UINT64 FlowContext,
    _Inout_ FWPS_CLASSIFY_OUT0* ClassifyOut)
{
    UNREFERENCED_PARAMETER(InFixedValues);
    UNREFERENCED_PARAMETER(LayerData);
    UNREFERENCED_PARAMETER(ClassifyContext);
    UNREFERENCED_PARAMETER(FlowContext);

    if ((ClassifyOut->rights & FWPS_RIGHT_ACTION_WRITE) == 0)
        return;

    NETX_DRIVER_RULE rule;
    if (!FindMatchingRule(InMetaValues, &rule) || !rule.HasIpv4)
    {
        ClassifyOut->actionType = FWP_ACTION_PERMIT;
        return;
    }

    UINT64 classifyHandle = 0;
    NTSTATUS status = FwpsAcquireClassifyHandle0((VOID*)ClassifyContext, 0, &classifyHandle);
    if (!NT_SUCCESS(status))
    {
        ClassifyOut->actionType = FWP_ACTION_PERMIT;
        return;
    }

    FWPS_BIND_REQUEST0* bindRequest = NULL;
    status = FwpsAcquireWritableLayerDataPointer0(
        classifyHandle,
        Filter->filterId,
        0,
        (PVOID*)&bindRequest,
        ClassifyOut);

    if (NT_SUCCESS(status) && bindRequest != NULL)
    {
        PSOCKADDR_IN addr = (PSOCKADDR_IN)&bindRequest->localAddressAndPort;
        addr->sin_family = AF_INET;
        addr->sin_addr.s_addr = rule.LocalIpv4;
        FwpsApplyModifiedLayerData0(classifyHandle, bindRequest, 0);
        ClassifyOut->actionType = FWP_ACTION_PERMIT;
        ClassifyOut->rights &= ~FWPS_RIGHT_ACTION_WRITE;
    }

    FwpsReleaseClassifyHandle0(classifyHandle);
}

VOID NTAPI NetxBindRedirectClassifyV6(
    _In_ const FWPS_INCOMING_VALUES0* InFixedValues,
    _In_ const FWPS_INCOMING_METADATA_VALUES0* InMetaValues,
    _Inout_opt_ VOID* LayerData,
    _In_opt_ const VOID* ClassifyContext,
    _In_ const FWPS_FILTER1* Filter,
    _In_ UINT64 FlowContext,
    _Inout_ FWPS_CLASSIFY_OUT0* ClassifyOut)
{
    UNREFERENCED_PARAMETER(InFixedValues);
    UNREFERENCED_PARAMETER(LayerData);
    UNREFERENCED_PARAMETER(ClassifyContext);
    UNREFERENCED_PARAMETER(FlowContext);

    if ((ClassifyOut->rights & FWPS_RIGHT_ACTION_WRITE) == 0)
        return;

    NETX_DRIVER_RULE rule;
    if (!FindMatchingRule(InMetaValues, &rule) || !rule.HasIpv6)
    {
        ClassifyOut->actionType = FWP_ACTION_PERMIT;
        return;
    }

    UINT64 classifyHandle = 0;
    NTSTATUS status = FwpsAcquireClassifyHandle0((VOID*)ClassifyContext, 0, &classifyHandle);
    if (!NT_SUCCESS(status))
    {
        ClassifyOut->actionType = FWP_ACTION_PERMIT;
        return;
    }

    FWPS_BIND_REQUEST0* bindRequest = NULL;
    status = FwpsAcquireWritableLayerDataPointer0(
        classifyHandle,
        Filter->filterId,
        0,
        (PVOID*)&bindRequest,
        ClassifyOut);

    if (NT_SUCCESS(status) && bindRequest != NULL)
    {
        PSOCKADDR_IN6 addr6 = (PSOCKADDR_IN6)&bindRequest->localAddressAndPort;
        addr6->sin6_family = AF_INET6;
        RtlCopyMemory(&addr6->sin6_addr, rule.LocalIpv6, 16);
        FwpsApplyModifiedLayerData0(classifyHandle, bindRequest, 0);
        ClassifyOut->actionType = FWP_ACTION_PERMIT;
        ClassifyOut->rights &= ~FWPS_RIGHT_ACTION_WRITE;
    }

    FwpsReleaseClassifyHandle0(classifyHandle);
}

NTSTATUS NTAPI NetxCalloutNotify(
    _In_ FWPS_CALLOUT_NOTIFY_TYPE NotifyType,
    _In_ const GUID* FilterKey,
    _Inout_ FWPS_FILTER1* Filter)
{
    UNREFERENCED_PARAMETER(NotifyType);
    UNREFERENCED_PARAMETER(FilterKey);
    UNREFERENCED_PARAMETER(Filter);
    return STATUS_SUCCESS;
}

NTSTATUS NetxRegisterCallouts(_In_ PDEVICE_OBJECT DeviceObject)
{
    KeInitializeSpinLock(&g_RuleLock);

    NTSTATUS status = FwpsRedirectHandleCreate0(&NETX_CALLOUT_BIND_REDIRECT_V4, 0, &g_RedirectHandle);
    if (!NT_SUCCESS(status))
        return status;

    FWPS_CALLOUT1 c4 = { 0 };
    c4.calloutKey = NETX_CALLOUT_BIND_REDIRECT_V4;
    c4.classifyFn = NetxBindRedirectClassifyV4;
    c4.notifyFn = NetxCalloutNotify;
    status = FwpsCalloutRegister1(DeviceObject, &c4, &g_CalloutIdV4);
    if (!NT_SUCCESS(status))
        return status;

    FWPS_CALLOUT1 c6 = { 0 };
    c6.calloutKey = NETX_CALLOUT_BIND_REDIRECT_V6;
    c6.classifyFn = NetxBindRedirectClassifyV6;
    c6.notifyFn = NetxCalloutNotify;
    status = FwpsCalloutRegister1(DeviceObject, &c6, &g_CalloutIdV6);
    return status;
}

VOID NetxUnregisterCallouts(VOID)
{
    if (g_CalloutIdV4 != 0)
    {
        FwpsCalloutUnregisterById0(g_CalloutIdV4);
        g_CalloutIdV4 = 0;
    }
    if (g_CalloutIdV6 != 0)
    {
        FwpsCalloutUnregisterById0(g_CalloutIdV6);
        g_CalloutIdV6 = 0;
    }
    if (g_RedirectHandle != NULL)
    {
        FwpsRedirectHandleDestroy0(g_RedirectHandle);
        g_RedirectHandle = NULL;
    }
}

NTSTATUS NetxSetRule(_In_ const NETX_DRIVER_RULE* Rule)
{
    KLOCK_QUEUE_HANDLE lockHandle;
    KeAcquireInStackQueuedSpinLock(&g_RuleLock, &lockHandle);

    NTSTATUS status = STATUS_INSUFFICIENT_RESOURCES;
    if (g_RuleCount < MAX_DRIVER_RULES)
    {
        g_Rules[g_RuleCount++] = *Rule;
        status = STATUS_SUCCESS;
    }

    KeReleaseInStackQueuedSpinLock(&lockHandle);
    return status;
}

VOID NetxClearRules(VOID)
{
    KLOCK_QUEUE_HANDLE lockHandle;
    KeAcquireInStackQueuedSpinLock(&g_RuleLock, &lockHandle);
    RtlZeroMemory(g_Rules, sizeof(g_Rules));
    g_RuleCount = 0;
    KeReleaseInStackQueuedSpinLock(&lockHandle);
}
