using NETX.ApplicationDiscovery;
using NETX.Network;
using NETX.Routing;
using Xunit;

namespace NETX.UnitTests;

public class DiscoveryAndRoutingTests
{
    [Fact]
    public async Task NetworkDiscovery_ReturnsAdaptersWithValidIds()
    {
        using var svc = new WindowsNetworkDiscoveryService();
        var adapters = await svc.GetAdaptersAsync();
        Assert.NotNull(adapters);
        foreach (var adapter in adapters)
        {
            Assert.NotEqual(Guid.Empty, adapter.InterfaceGuid);
            Assert.False(string.IsNullOrWhiteSpace(adapter.FriendlyName));
        }
    }

    [Fact]
    public async Task AppDiscovery_DeduplicatesAppIds()
    {
        var svc = new WindowsAppDiscoveryService();
        var apps = await svc.ScanAsync();
        Assert.NotNull(apps);
        var distinctCount = apps.Select(a => a.AppId).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        Assert.Equal(apps.Count, distinctCount);
    }

    [Fact]
    public void RoutingEngine_ReportsAccurateCapabilities()
    {
        var engine = new UserModeRoutingEngine();
        var caps = engine.GetCapabilities();
        Assert.True(caps.RequiresElevation);
        Assert.False(caps.RequiresKernelDriver);
        Assert.NotEmpty(caps.Limitations);
    }
}
