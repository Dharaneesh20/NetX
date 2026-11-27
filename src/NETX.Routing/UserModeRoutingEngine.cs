using NETX.Contracts.Models;
using NETX.Contracts.Services;

namespace NETX.Routing;

/// <summary>
/// Coordinates routing rules between NETX.App and the privileged NETX.Service via IPC.
/// Never claims enforcement succeeded when NETX.Service is offline or un-elevated.
/// </summary>
public sealed class UserModeRoutingEngine : IRoutingEngine
{
    private readonly INetxServiceClient _serviceClient;
    private readonly List<RoutingRule> _activeRules = [];
    private bool _isRunning;

    public bool IsRunning => _isRunning;
    public bool EnableKillSwitch { get; set; }

    public UserModeRoutingEngine(INetxServiceClient? serviceClient = null)
    {
        _serviceClient = serviceClient ?? new IpcNetxServiceClient();
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        var status = await _serviceClient.GetStatusAsync(ct);
        _isRunning = status is { IsRunning: true };
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        _isRunning = false;
        await ClearAllRulesAsync(ct);
    }

    public async Task ApplyRulesAsync(IEnumerable<RoutingRule> rules, CancellationToken ct = default)
    {
        var list = rules.ToList();
        var response = await _serviceClient.ApplyRulesAsync(list, EnableKillSwitch, ct);
        if (!response.Success)
        {
            throw new InvalidOperationException(response.ErrorMessage ?? "Failed to apply routing rules via NETX.Service.");
        }

        _activeRules.Clear();
        _activeRules.AddRange(list);
        _isRunning = true;
    }

    public async Task ClearAllRulesAsync(CancellationToken ct = default)
    {
        await _serviceClient.ClearRulesAsync(ct);
        _activeRules.Clear();
    }

    public RoutingEngineCapabilities GetCapabilities() => new(
        SupportsPerAppRouting: true,
        RequiresElevation: true,
        RequiresKernelDriver: false,
        Description: "Enforces per-application interface pinning & kill-switch via WFP (ALE_AUTH_CONNECT_V4/V6) " +
                     "inside the elevated NETX.Service. Transparent source-IP redirection across non-default NICs " +
                     "requires a signed WFP ALE_BIND_REDIRECT kernel callout driver.",
        Limitations:
        [
            "Requires NETX.Service running with administrator/LocalSystem privileges.",
            "Established sockets do not migrate automatically; apps must open new connections or restart.",
            "User-mode WFP ALE_AUTH_CONNECT enforces interface pinning/kill-switch; transparent socket source-IP rewriting requires a signed kernel callout driver.",
            "IPv4 and IPv6 are enforced on separate WFP layers.",
        ]);
}
