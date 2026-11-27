using NETX.ApplicationDiscovery;
using NETX.Contracts.Ipc;
using NETX.Contracts.Models;
using NETX.Contracts.Services;
using NETX.Routing;
using NETX.Storage;
using Xunit;

namespace NETX.UnitTests;

public class FailureAndSecurityTests
{
    [Fact]
    public void Validator_RejectsOversizedRuleListAndInvalidAction()
    {
        var tooMany = Enumerable.Range(0, IpcRequestValidator.MaxRulesPerRequest + 1)
            .Select(i => new RoutingRule { AppId = $"win32:app{i}", InterfaceGuid = Guid.NewGuid() })
            .ToList();

        var (okSize, errSize) = IpcRequestValidator.Validate(new IpcRequest
        {
            Command = IpcCommandType.ApplyRules,
            Rules = tooMany
        });
        Assert.False(okSize);
        Assert.Contains("exceeds maximum", errSize, StringComparison.OrdinalIgnoreCase);

        var (okAction, errAction) = IpcRequestValidator.Validate(new IpcRequest
        {
            Command = IpcCommandType.ApplyRules,
            Rules = [new RoutingRule { AppId = "win32:x", InterfaceGuid = Guid.NewGuid(), Action = (RuleAction)99 }]
        });
        Assert.False(okAction);
        Assert.Contains("invalid Action", errAction, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WfpEngine_WhenSessionNotOpen_FailsSafelyWithoutThrowing()
    {
        using var wfp = new WfpFirewallEngine();
        Assert.False(wfp.IsSessionOpen);
        var (success, _, error) = wfp.ApplyRules(
            [new RoutingRule { AppId = "win32:x", InterfaceGuid = Guid.NewGuid(), ExecutablePath = @"C:\Windows\System32\notepad.exe" }],
            enableKillSwitch: true);
        Assert.False(success);
        Assert.NotNull(error);
    }

    [Fact]
    public async Task NetworkAliases_PersistAcrossRepositoryReopen()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"netx_alias_{Guid.NewGuid():N}.db");
        var ifaceGuid = Guid.NewGuid();
        try
        {
            await using (var repo1 = new SqlitePresetRepository(dbPath))
            {
                await repo1.InitializeAsync();
                await repo1.SaveNetworkAliasAsync(ifaceGuid, "Gaming Fiber");
            }

            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

            await using (var repo2 = new SqlitePresetRepository(dbPath))
            {
                await repo2.InitializeAsync();
                var aliases = await repo2.GetNetworkAliasesAsync();
                Assert.True(aliases.TryGetValue(ifaceGuid, out var name));
                Assert.Equal("Gaming Fiber", name);
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task AppDiscovery_RefreshRunningStatus_PopulatesProcessInfo()
    {
        var svc = new WindowsAppDiscoveryService();
        var apps = new[]
        {
            new AppEntry
            {
                AppId = "win32:dotnet",
                DisplayName = "dotnet",
                ExecutablePath = Environment.ProcessPath
            }
        };
        await svc.RefreshRunningStatusAsync(apps);
        Assert.True(apps[0].IsRunning);
        Assert.NotEmpty(apps[0].ActiveProcesses);
    }

    [Fact]
    public async Task RoutingEngine_StopAsync_ClearsRulesAndStops()
    {
        var client = new TrackingServiceClient();
        var engine = new UserModeRoutingEngine(client);
        await engine.ApplyRulesAsync([new RoutingRule { AppId = "win32:a", InterfaceGuid = Guid.NewGuid() }]);
        Assert.True(engine.IsRunning);

        await engine.StopAsync();
        Assert.False(engine.IsRunning);
        Assert.True(client.Cleared);
    }

    [Fact]
    public void NetworkInterface_EmptyLists_DoNotThrowOnPrimaryProperties()
    {
        var nic = new NetworkInterface
        {
            InterfaceGuid = Guid.NewGuid(),
            FriendlyName = "Bluetooth",
            IPv4Addresses = [],
            IPv6Addresses = [],
            DnsServers = [],
            DefaultGateway = null
        };
        Assert.Equal("–", nic.PrimaryIPv4);
        Assert.Equal("–", nic.PrimaryIPv6);
        Assert.Equal("–", nic.PrimaryDns);
        Assert.Equal("–", nic.GatewayDisplay);
    }

    private sealed class TrackingServiceClient : INetxServiceClient
    {
        public bool IsConnected => true;
        public bool Cleared { get; private set; }
        public Task<ServiceStatusDto?> GetStatusAsync(CancellationToken ct = default)
            => Task.FromResult<ServiceStatusDto?>(new ServiceStatusDto { IsRunning = true, IsElevated = true, WfpSessionActive = true });
        public Task<IpcResponse> ApplyRulesAsync(IEnumerable<RoutingRule> rules, bool enableKillSwitch, CancellationToken ct = default)
            => Task.FromResult(new IpcResponse { Success = true });
        public Task<IpcResponse> ClearRulesAsync(CancellationToken ct = default)
        {
            Cleared = true;
            return Task.FromResult(new IpcResponse { Success = true });
        }
        public Task<IReadOnlyList<RoutingRule>> GetActiveRulesAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<RoutingRule>>([]);
    }
}
