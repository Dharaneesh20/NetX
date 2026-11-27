using System.Runtime.InteropServices;

namespace NETX.Routing;

/// <summary>
/// Native Windows Filtering Platform (fwpuclnt.dll) and IP Helper (iphlpapi.dll) P/Invoke definitions.
/// Designed for x64 Windows 10/11.
/// </summary>
internal static unsafe class WfpNative
{
    public const uint RPC_C_AUTHN_WINNT = 10;
    public const uint FWPM_SESSION_FLAG_DYNAMIC = 0x00000001;

    public const uint FWP_ACTION_FLAG_TERMINATING = 0x00001000;
    public const uint FWP_ACTION_BLOCK = 0x00000001 | FWP_ACTION_FLAG_TERMINATING;
    public const uint FWP_ACTION_PERMIT = 0x00000002 | FWP_ACTION_FLAG_TERMINATING;

    public static readonly Guid FWPM_LAYER_ALE_AUTH_CONNECT_V4 = new("c38d57d1-05a7-4c33-904f-7fbceee60e82");
    public static readonly Guid FWPM_LAYER_ALE_AUTH_CONNECT_V6 = new("4a72393b-319f-44bc-84c3-ba54dcb3b6b4");

    public static readonly Guid FWPM_CONDITION_ALE_APP_ID = new("d78e1e87-8644-4ea5-9437-d809ecefc971");
    public static readonly Guid FWPM_CONDITION_IP_LOCAL_INTERFACE = new("4cd62a49-59c3-4969-b7f3-da5d5d15836d");

    public static readonly Guid NetxProviderKey = new("8b4f7c12-3e21-4a90-b123-000000000001");
    public static readonly Guid NetxSubLayerKey = new("8b4f7c12-3e21-4a90-b123-000000000002");

    public enum FWP_DATA_TYPE : uint
    {
        FWP_EMPTY = 0,
        FWP_UINT8 = 1,
        FWP_UINT16 = 2,
        FWP_UINT32 = 3,
        FWP_UINT64 = 4,
        FWP_BYTE_BLOB_TYPE = 9,
    }

    public enum FWP_MATCH_TYPE : uint
    {
        FWP_MATCH_EQUAL = 0,
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct FWPM_DISPLAY_DATA0
    {
        public string? name;
        public string? description;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct FWPM_SESSION0
    {
        public Guid sessionKey;
        public FWPM_DISPLAY_DATA0 displayData;
        public uint flags;
        public uint txnWaitTimeoutInMSec;
        public uint processId;
        public IntPtr sid;
        public string? username;
        [MarshalAs(UnmanagedType.Bool)]
        public bool kernelMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FWPM_SUBLAYER0
    {
        public Guid subLayerKey;
        public FWPM_DISPLAY_DATA0 displayData;
        public ushort flags;
        public IntPtr providerKey;
        public FWP_BYTE_BLOB providerData;
        public ushort weight;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FWP_BYTE_BLOB
    {
        public uint size;
        public byte* data;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct FWP_VALUE0
    {
        [FieldOffset(0)]
        public FWP_DATA_TYPE type;
        [FieldOffset(8)]
        public byte uint8;
        [FieldOffset(8)]
        public ushort uint16;
        [FieldOffset(8)]
        public uint uint32;
        [FieldOffset(8)]
        public ulong* uint64;
        [FieldOffset(8)]
        public FWP_BYTE_BLOB* byteBlob;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct FWP_CONDITION_VALUE0
    {
        [FieldOffset(0)]
        public FWP_DATA_TYPE type;
        [FieldOffset(8)]
        public ulong* uint64;
        [FieldOffset(8)]
        public FWP_BYTE_BLOB* byteBlob;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FWPM_FILTER_CONDITION0
    {
        public Guid fieldKey;
        public FWP_MATCH_TYPE matchType;
        public FWP_CONDITION_VALUE0 conditionValue;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FWPM_ACTION0
    {
        public uint type;
        public Guid filterType;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FWPM_FILTER0
    {
        public Guid filterKey;
        public FWPM_DISPLAY_DATA0 displayData;
        public uint flags;
        public IntPtr providerKey;
        public FWP_BYTE_BLOB providerData;
        public Guid layerKey;
        public Guid subLayerKey;
        public FWP_VALUE0 weight;
        public uint numFilterConditions;
        public FWPM_FILTER_CONDITION0* filterCondition;
        public FWPM_ACTION0 action;
        public ulong rawContext;
        public IntPtr reserved;
        public ulong filterId;
        public FWP_VALUE0 effectiveWeight;
    }

    [DllImport("fwpuclnt.dll", CharSet = CharSet.Unicode)]
    public static extern uint FwpmEngineOpen0(
        string? serverName,
        uint authnService,
        IntPtr authIdentity,
        ref FWPM_SESSION0 session,
        out IntPtr engineHandle);

    [DllImport("fwpuclnt.dll")]
    public static extern uint FwpmEngineClose0(IntPtr engineHandle);

    [DllImport("fwpuclnt.dll")]
    public static extern uint FwpmTransactionBegin0(IntPtr engineHandle, uint flags);

    [DllImport("fwpuclnt.dll")]
    public static extern uint FwpmTransactionCommit0(IntPtr engineHandle);

    [DllImport("fwpuclnt.dll")]
    public static extern uint FwpmTransactionAbort0(IntPtr engineHandle);

    [DllImport("fwpuclnt.dll")]
    public static extern uint FwpmSubLayerAdd0(
        IntPtr engineHandle,
        ref FWPM_SUBLAYER0 subLayer,
        IntPtr sd);

    [DllImport("fwpuclnt.dll", CharSet = CharSet.Unicode)]
    public static extern uint FwpmGetAppIdFromFileName0(
        string fileName,
        out FWP_BYTE_BLOB* appId);

    [DllImport("fwpuclnt.dll")]
    public static extern void FwpmFreeMemory0(void** p);

    [DllImport("fwpuclnt.dll")]
    public static extern uint FwpmFilterAdd0(
        IntPtr engineHandle,
        ref FWPM_FILTER0 filter,
        IntPtr sd,
        out ulong id);

    [DllImport("fwpuclnt.dll")]
    public static extern uint FwpmFilterDeleteById0(
        IntPtr engineHandle,
        ulong id);

    [DllImport("iphlpapi.dll")]
    public static extern int ConvertInterfaceGuidToLuid(
        ref Guid interfaceGuid,
        out ulong interfaceLuid);
}
