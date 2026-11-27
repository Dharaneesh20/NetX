using NETX.Contracts.Ipc;
using NETX.Contracts.Models;
using NETX.Contracts.Services;
using NETX.Routing;
using Xunit;

namespace NETX.UnitTests;

public class RoutingAndIpcTests
{
    [Fact]
    public void Validator_RejectsNullAndBadVersion()
    {
        var (okNull, _) = IpcRequestValidator.Validate(null);
        Assert.False(okNull);

        var (okVer, errVer) = IpcRequestValidator.Validate(new IpcRequest { Version = 999 });
        Assert.False(okVer);
        Assert.Contains("protocol version", errVer, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validator_RejectsPathTraversalAndRelativePaths()
    {
        var reqTraversal = new IpcRequest
        {
            Command = IpcCommandType.ApplyRules,
            Rules =
            [
                new RoutingRule
                {
                    AppId = "win32:abc",
                    InterfaceGuid = Guid.NewGuid(),
                    ExecutablePath = @"C:\Program Files\App\..\..\Windows\System32\cmd.exe"
                }
            ]
        };
        var (ok1, err1) = IpcRequestValidator.Validate(reqTraversal);
        Assert.False(ok1);
        Assert.Contains("traversal", err1, StringComparison.OrdinalIgnoreCase);

        var reqRelative = new IpcRequest
        {
            Command = IpcCommandType.ApplyRules,
            Rules =
            [
                new RoutingRule
                {
                    AppId = "win32:abc",
                    InterfaceGuid = Guid.NewGuid(),
                    ExecutablePath = @"relative\app.exe"
                }
            ]
        };
        var (ok2, err2) = IpcRequestValidator.Validate(reqRelative);
        Assert.False(ok2);
        Assert.Contains("fully qualified", err2, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validator_RejectsEmptyGuidAndEmptyAppId()
    {
        var (okGuid, _) = IpcRequestValidator.Validate(new IpcRequest
        {
            Command = IpcCommandType.ApplyRules,
            Rules = [new RoutingRule { AppId = "win32:abc", InterfaceGuid = Guid.Empty }]
        });
        Assert.False(okGuid);

        var (okApp, _) = IpcRequestValidator.Validate(new IpcRequest
        {
            Command = IpcCommandType.ApplyRules,
            Rules = [new RoutingRule { AppId = "", InterfaceGuid = Guid.NewGuid() }]
        });
        Assert.False(okApp);
    }

    [Fact]
    public void Validator_AcceptsValidApplyRulesRequest()
    {
        var (ok, err) = IpcRequestValidator.Validate(new IpcRequest
        {
            Command = IpcCommandType.ApplyRules,
            Rules =
            [
                new RoutingRule
                {
                    AppId = "win32:123456",
                    InterfaceGuid = Guid.NewGuid(),
                    ExecutablePath = @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                    Action = RuleAction.Route
                }
            ]
        });
        Assert.True(ok, err);
    }

    [Fact]
    public async Task RoutingEngine_ThrowsWhenServiceOffline_NeverFakesSuccess()
    {
        var engine = new UserModeRoutingEngine(new FakeOfflineServiceClient());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            engine.ApplyRulesAsync([new RoutingRule { AppId = "win32:test", InterfaceGuid = Guid.NewGuid() }]));
    }

    [Fact]
    public async Task RoutingEngine_SucceedsWhenServiceAcceptsRules()
    {
        var engine = new UserModeRoutingEngine(new FakeOnlineServiceClient());
        await engine.ApplyRulesAsync([new RoutingRule { AppId = "win32:test", InterfaceGuid = Guid.NewGuid() }]);
        Assert.True(engine.IsRunning);
    }

    private sealed class FakeOfflineServiceClient : INetxServiceClient
    {
        public bool IsConnected => false;
        public Task<ServiceStatusDto?> GetStatusAsync(CancellationToken ct = default) => Task.FromResult<ServiceStatusDto?>(null);
        public Task<IpcResponse> ApplyRulesAsync(IEnumerable<RoutingRule> rules, bool enableKillSwitch, CancellationToken ct = default)
            => Task.FromResult(new IpcResponse { Success = false, ErrorMessage = "NETX.Service is offline." });
        public Task<IpcResponse> ClearRulesAsync(CancellationToken ct = default)
            => Task.FromResult(new IpcResponse { Success = false });
        public Task<IReadOnlyList<RoutingRule>> GetActiveRulesAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<RoutingRule>>([]);
    }

    private sealed class FakeOnlineServiceClient : INetxServiceClient
    {
        public bool IsConnected => true;
        public Task<ServiceStatusDto?> GetStatusAsync(CancellationToken ct = default)
            => Task.FromResult<ServiceStatusDto?>(new ServiceStatusDto { IsRunning = true, IsElevated = true, WfpSessionActive = true });
        public Task<IpcResponse> ApplyRulesAsync(IEnumerable<RoutingRule> rules, bool enableKillSwitch, CancellationToken ct = default)
            => Task.FromResult(new IpcResponse { Success = true });
        public Task<IpcResponse> ClearRulesAsync(CancellationToken ct = default)
            => Task.FromResult(new IpcResponse { Success = true });
        public Task<IReadOnlyList<RoutingRule>> GetActiveRulesAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<RoutingRule>>([]);
    }
}
