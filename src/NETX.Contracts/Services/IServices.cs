using NETX.Contracts.Models;

namespace NETX.Contracts.Services;

public interface INetworkDiscoveryService
{
    Task<IReadOnlyList<NetworkInterface>> GetAdaptersAsync(CancellationToken ct = default);
    Task<NetworkStats> MeasureAsync(Guid interfaceGuid, CancellationToken ct = default);
    IAsyncEnumerable<NetworkInterface> WatchAdapterChangesAsync(CancellationToken ct);
    void SetUserAlias(Guid interfaceGuid, string alias);
}

public interface IAppDiscoveryService
{
    Task<IReadOnlyList<AppEntry>> ScanAsync(CancellationToken ct = default);
    Task RefreshRunningStatusAsync(IEnumerable<AppEntry> apps, CancellationToken ct = default);
    Task<string?> ExtractIconAsync(AppEntry app, CancellationToken ct = default);
}

public interface IPresetRepository
{
    Task<IReadOnlyList<Preset>> GetAllAsync(CancellationToken ct = default);
    Task<Preset?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<Preset> CreateAsync(Preset preset, CancellationToken ct = default);
    Task UpdateAsync(Preset preset, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task<Preset?> GetActiveAsync(CancellationToken ct = default);
    Task SetActiveAsync(int id, CancellationToken ct = default);
    Task ClearActiveAsync(CancellationToken ct = default);
}

public interface IRoutingEngine
{
    bool IsRunning { get; }
    Task StartAsync(CancellationToken ct = default);
    Task StopAsync(CancellationToken ct = default);
    Task ApplyRulesAsync(IEnumerable<RoutingRule> rules, CancellationToken ct = default);
    Task ClearAllRulesAsync(CancellationToken ct = default);
    RoutingEngineCapabilities GetCapabilities();
}

public record RoutingEngineCapabilities(
    bool SupportsPerAppRouting,
    bool RequiresElevation,
    bool RequiresKernelDriver,
    string Description,
    string[] Limitations);

public interface IMonitoringService
{
    IAsyncEnumerable<NetworkStats> StreamInterfaceStatsAsync(Guid interfaceGuid, CancellationToken ct);
    IAsyncEnumerable<AppNetworkStats> StreamAppStatsAsync(string appId, CancellationToken ct);
}
