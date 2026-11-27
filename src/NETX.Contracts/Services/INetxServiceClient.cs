using NETX.Contracts.Ipc;
using NETX.Contracts.Models;

namespace NETX.Contracts.Services;

/// <summary>Client interface for communicating with the privileged NETX.Service over named pipes.</summary>
public interface INetxServiceClient
{
    bool IsConnected { get; }
    Task<ServiceStatusDto?> GetStatusAsync(CancellationToken ct = default);
    Task<IpcResponse> ApplyRulesAsync(IEnumerable<RoutingRule> rules, bool enableKillSwitch, CancellationToken ct = default);
    Task<IpcResponse> ClearRulesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<RoutingRule>> GetActiveRulesAsync(CancellationToken ct = default);
}
