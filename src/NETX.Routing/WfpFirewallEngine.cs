using System.Runtime.InteropServices;
using NETX.Contracts.Models;

namespace NETX.Routing;

/// <summary>
/// Manages dynamic Windows Filtering Platform (WFP) filters for per-application
/// interface pinning and kill-switch enforcement on ALE_AUTH_CONNECT_V4/V6.
/// Requires administrator/LocalSystem privileges to open the WFP engine.
/// </summary>
public sealed unsafe class WfpFirewallEngine : IDisposable
{
    private IntPtr _engineHandle;
    private readonly List<ulong> _installedFilterIds = [];
    private readonly object _sync = new();

    public bool IsSessionOpen => _engineHandle != IntPtr.Zero;
    public int ActiveFilterCount
    {
        get { lock (_sync) return _installedFilterIds.Count; }
    }

    public bool TryOpenSession(out string? error)
    {
        lock (_sync)
        {
            if (_engineHandle != IntPtr.Zero)
            {
                error = null;
                return true;
            }

            var session = new WfpNative.FWPM_SESSION0
            {
                displayData = new WfpNative.FWPM_DISPLAY_DATA0
                {
                    name = "NETX Routing Session",
                    description = "Dynamic WFP session for NETX per-application network enforcement"
                },
                flags = WfpNative.FWPM_SESSION_FLAG_DYNAMIC
            };

            uint status = WfpNative.FwpmEngineOpen0(
                null,
                WfpNative.RPC_C_AUTHN_WINNT,
                IntPtr.Zero,
                ref session,
                out _engineHandle);

            if (status != 0)
            {
                _engineHandle = IntPtr.Zero;
                error = $"FwpmEngineOpen0 failed with Win32/RPC status 0x{status:X8}.";
                return false;
            }

            var subLayer = new WfpNative.FWPM_SUBLAYER0
            {
                subLayerKey = WfpNative.NetxSubLayerKey,
                displayData = new WfpNative.FWPM_DISPLAY_DATA0
                {
                    name = "NETX SubLayer",
                    description = "Sublayer for NETX per-application routing filters"
                },
                weight = 0x8000
            };

            uint subStatus = WfpNative.FwpmSubLayerAdd0(_engineHandle, ref subLayer, IntPtr.Zero);
            // FWP_E_ALREADY_EXISTS = 0x80320009
            if (subStatus != 0 && subStatus != 0x80320009)
            {
                WfpNative.FwpmEngineClose0(_engineHandle);
                _engineHandle = IntPtr.Zero;
                error = $"FwpmSubLayerAdd0 failed with status 0x{subStatus:X8}.";
                return false;
            }

            error = null;
            return true;
        }
    }

    public (bool Success, List<string> Warnings, string? Error) ApplyRules(
        IReadOnlyList<RoutingRule> rules,
        bool enableKillSwitch)
    {
        var warnings = new List<string>();
        lock (_sync)
        {
            if (_engineHandle == IntPtr.Zero)
            {
                return (false, warnings, "WFP session is not open.");
            }

            uint tx = WfpNative.FwpmTransactionBegin0(_engineHandle, 0);
            if (tx != 0)
            {
                return (false, warnings, $"FwpmTransactionBegin0 failed: 0x{tx:X8}");
            }

            try
            {
                RemoveInstalledFiltersUnsafe();

                foreach (var rule in rules)
                {
                    if (string.IsNullOrWhiteSpace(rule.ExecutablePath) || !File.Exists(rule.ExecutablePath))
                    {
                        warnings.Add($"Skipped rule for '{rule.AppId}': executable path missing or not found.");
                        continue;
                    }

                    Guid ifaceGuid = rule.InterfaceGuid;
                    int luidRes = WfpNative.ConvertInterfaceGuidToLuid(ref ifaceGuid, out ulong ifaceLuid);
                    if (luidRes != 0)
                    {
                        warnings.Add($"Skipped rule for '{Path.GetFileName(rule.ExecutablePath)}': interface {ifaceGuid} LUID lookup failed ({luidRes}).");
                        continue;
                    }

                    WfpNative.FWP_BYTE_BLOB* appIdBlob = null;
                    uint appIdStatus = WfpNative.FwpmGetAppIdFromFileName0(rule.ExecutablePath, out appIdBlob);
                    if (appIdStatus != 0 || appIdBlob == null)
                    {
                        warnings.Add($"Skipped '{Path.GetFileName(rule.ExecutablePath)}': FwpmGetAppIdFromFileName0 returned 0x{appIdStatus:X8}.");
                        continue;
                    }

                    try
                    {
                        if (rule.Action == RuleAction.Route)
                        {
                            // Permit traffic on the assigned interface (higher weight = 15)
                            AddInterfaceFilter(appIdBlob, ifaceLuid, permit: true, weight: 15, WfpNative.FWPM_LAYER_ALE_AUTH_CONNECT_V4);
                            AddInterfaceFilter(appIdBlob, ifaceLuid, permit: true, weight: 15, WfpNative.FWPM_LAYER_ALE_AUTH_CONNECT_V6);
                        }

                        if (enableKillSwitch || rule.Action == RuleAction.Block)
                        {
                            // Block traffic on all other interfaces (lower weight = 10)
                            AddAppBlockFilter(appIdBlob, weight: 10, WfpNative.FWPM_LAYER_ALE_AUTH_CONNECT_V4);
                            AddAppBlockFilter(appIdBlob, weight: 10, WfpNative.FWPM_LAYER_ALE_AUTH_CONNECT_V6);
                        }
                    }
                    finally
                    {
                        void* p = appIdBlob;
                        WfpNative.FwpmFreeMemory0(&p);
                    }
                }

                uint commit = WfpNative.FwpmTransactionCommit0(_engineHandle);
                if (commit != 0)
                {
                    WfpNative.FwpmTransactionAbort0(_engineHandle);
                    return (false, warnings, $"FwpmTransactionCommit0 failed: 0x{commit:X8}");
                }

                return (true, warnings, null);
            }
            catch (Exception ex)
            {
                WfpNative.FwpmTransactionAbort0(_engineHandle);
                return (false, warnings, ex.Message);
            }
        }
    }

    public void ClearAllFilters()
    {
        lock (_sync)
        {
            if (_engineHandle == IntPtr.Zero) return;
            if (WfpNative.FwpmTransactionBegin0(_engineHandle, 0) != 0) return;
            try
            {
                RemoveInstalledFiltersUnsafe();
                WfpNative.FwpmTransactionCommit0(_engineHandle);
            }
            catch
            {
                WfpNative.FwpmTransactionAbort0(_engineHandle);
            }
        }
    }

    private void RemoveInstalledFiltersUnsafe()
    {
        foreach (var id in _installedFilterIds)
        {
            WfpNative.FwpmFilterDeleteById0(_engineHandle, id);
        }
        _installedFilterIds.Clear();
    }

    private void AddInterfaceFilter(
        WfpNative.FWP_BYTE_BLOB* appIdBlob,
        ulong interfaceLuid,
        bool permit,
        byte weight,
        Guid layerKey)
    {
        var conditions = stackalloc WfpNative.FWPM_FILTER_CONDITION0[2];
        conditions[0] = new WfpNative.FWPM_FILTER_CONDITION0
        {
            fieldKey = WfpNative.FWPM_CONDITION_ALE_APP_ID,
            matchType = WfpNative.FWP_MATCH_TYPE.FWP_MATCH_EQUAL,
            conditionValue = new WfpNative.FWP_CONDITION_VALUE0
            {
                type = WfpNative.FWP_DATA_TYPE.FWP_BYTE_BLOB_TYPE,
                byteBlob = appIdBlob
            }
        };
        conditions[1] = new WfpNative.FWPM_FILTER_CONDITION0
        {
            fieldKey = WfpNative.FWPM_CONDITION_IP_LOCAL_INTERFACE,
            matchType = WfpNative.FWP_MATCH_TYPE.FWP_MATCH_EQUAL,
            conditionValue = new WfpNative.FWP_CONDITION_VALUE0
            {
                type = WfpNative.FWP_DATA_TYPE.FWP_UINT64,
                uint64 = &interfaceLuid
            }
        };

        var filter = new WfpNative.FWPM_FILTER0
        {
            displayData = new WfpNative.FWPM_DISPLAY_DATA0
            {
                name = "NETX App Interface Rule",
                description = "Permits app traffic only on assigned interface"
            },
            layerKey = layerKey,
            subLayerKey = WfpNative.NetxSubLayerKey,
            weight = new WfpNative.FWP_VALUE0
            {
                type = WfpNative.FWP_DATA_TYPE.FWP_UINT8,
                uint8 = weight
            },
            numFilterConditions = 2,
            filterCondition = conditions,
            action = new WfpNative.FWPM_ACTION0
            {
                type = permit ? WfpNative.FWP_ACTION_PERMIT : WfpNative.FWP_ACTION_BLOCK
            }
        };

        uint res = WfpNative.FwpmFilterAdd0(_engineHandle, ref filter, IntPtr.Zero, out ulong filterId);
        if (res != 0)
            throw new InvalidOperationException($"FwpmFilterAdd0 (interface) failed: 0x{res:X8}");
        _installedFilterIds.Add(filterId);
    }

    private void AddAppBlockFilter(WfpNative.FWP_BYTE_BLOB* appIdBlob, byte weight, Guid layerKey)
    {
        var condition = new WfpNative.FWPM_FILTER_CONDITION0
        {
            fieldKey = WfpNative.FWPM_CONDITION_ALE_APP_ID,
            matchType = WfpNative.FWP_MATCH_TYPE.FWP_MATCH_EQUAL,
            conditionValue = new WfpNative.FWP_CONDITION_VALUE0
            {
                type = WfpNative.FWP_DATA_TYPE.FWP_BYTE_BLOB_TYPE,
                byteBlob = appIdBlob
            }
        };

        var filter = new WfpNative.FWPM_FILTER0
        {
            displayData = new WfpNative.FWPM_DISPLAY_DATA0
            {
                name = "NETX App KillSwitch Block",
                description = "Blocks app traffic on non-assigned interfaces"
            },
            layerKey = layerKey,
            subLayerKey = WfpNative.NetxSubLayerKey,
            weight = new WfpNative.FWP_VALUE0
            {
                type = WfpNative.FWP_DATA_TYPE.FWP_UINT8,
                uint8 = weight
            },
            numFilterConditions = 1,
            filterCondition = &condition,
            action = new WfpNative.FWPM_ACTION0
            {
                type = WfpNative.FWP_ACTION_BLOCK
            }
        };

        uint res = WfpNative.FwpmFilterAdd0(_engineHandle, ref filter, IntPtr.Zero, out ulong filterId);
        if (res != 0)
            throw new InvalidOperationException($"FwpmFilterAdd0 (block) failed: 0x{res:X8}");
        _installedFilterIds.Add(filterId);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_engineHandle != IntPtr.Zero)
            {
                WfpNative.FwpmEngineClose0(_engineHandle);
                _engineHandle = IntPtr.Zero;
                _installedFilterIds.Clear();
            }
        }
    }
}
