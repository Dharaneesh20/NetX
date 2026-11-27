using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using NETX.Contracts.Models;
using NETX.Contracts.Services;
using NativeNetworkInterface = System.Net.NetworkInformation.NetworkInterface;
using ContractNetworkInterface = NETX.Contracts.Models.NetworkInterface;

namespace NETX.Network;

/// <summary>
/// Discovers network adapters using .NET's NetworkInterface APIs and
/// Windows IP Helper (GetAdaptersAddresses) for enriched data.
/// Falls back gracefully when elevated APIs are unavailable.
/// </summary>
public sealed class WindowsNetworkDiscoveryService : INetworkDiscoveryService, IDisposable
{
    private readonly Dictionary<Guid, string> _userAliases = new();
    private readonly Dictionary<Guid, (long bytesSent, long bytesReceived, DateTime ts)> _prevCounters = new();
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<IReadOnlyList<ContractNetworkInterface>> GetAdaptersAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            return await Task.Run(EnumerateAdapters, ct);
        }
        finally { _lock.Release(); }
    }

    private List<ContractNetworkInterface> EnumerateAdapters()
    {
        var result = new List<ContractNetworkInterface>();

        NativeNetworkInterface[] ifaces;
        try { ifaces = NativeNetworkInterface.GetAllNetworkInterfaces(); }
        catch { return result; }

        foreach (var iface in ifaces)
        {
            if (iface.OperationalStatus == OperationalStatus.Unknown &&
                iface.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                continue;

            try
            {
                var props = iface.GetIPProperties();
                var ipv4 = new List<string>();
                var ipv6 = new List<string>();
                string? gateway = null;
                var dns = new List<string>();

                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        ipv4.Add(ua.Address.ToString());
                    else if (ua.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
                        ipv6.Add(ua.Address.ToString());
                }
                foreach (var gw in props.GatewayAddresses)
                    gateway ??= gw.Address.ToString();
                foreach (var d in props.DnsAddresses)
                    dns.Add(d.ToString());

                // Parse GUID from Id string
                Guid ifaceGuid = Guid.TryParse(iface.Id, out var g) ? g : Guid.NewGuid();
                bool hasAlias = _userAliases.TryGetValue(ifaceGuid, out var alias);

                var speed = GetInterfaceSpeeds(iface, ifaceGuid);

                result.Add(new ContractNetworkInterface
                {
                    InterfaceGuid = ifaceGuid,
                    InterfaceIndex = GetIfIndex(iface),
                    AdapterName = iface.Id,
                    FriendlyName = iface.Name,
                    UserAlias = hasAlias ? alias! : string.Empty,
                    Description = iface.Description,
                    MacAddress = FormatMac(iface.GetPhysicalAddress().GetAddressBytes()),
                    IPv4Addresses = ipv4,
                    IPv6Addresses = ipv6,
                    DefaultGateway = gateway,
                    DnsServers = dns,
                    InterfaceType = MapType(iface.NetworkInterfaceType),
                    ConnectionStatus = MapStatus(iface.OperationalStatus),
                    NetworkCategory = NetworkCategory.Unknown,
                    LinkSpeedBps = iface.Speed,
                    IsVirtual = IsVirtualAdapter(iface),
                    UploadSpeedBps = speed.up,
                    DownloadSpeedBps = speed.down,
                });
            }
            catch { /* skip broken adapters */ }
        }

        return result;
    }

    private (double up, double down) GetInterfaceSpeeds(NativeNetworkInterface iface, Guid guid)
    {
        try
        {
            var stats = iface.GetIPStatistics();
            var now = DateTime.UtcNow;
            if (_prevCounters.TryGetValue(guid, out var prev))
            {
                var elapsed = (now - prev.ts).TotalSeconds;
                if (elapsed > 0)
                {
                    double up = (stats.BytesSent - prev.bytesSent) / elapsed;
                    double down = (stats.BytesReceived - prev.bytesReceived) / elapsed;
                    _prevCounters[guid] = (stats.BytesSent, stats.BytesReceived, now);
                    return (Math.Max(0, up), Math.Max(0, down));
                }
            }
            _prevCounters[guid] = (stats.BytesSent, stats.BytesReceived, now);
        }
        catch { }
        return (0, 0);
    }

    public async Task<NetworkStats> MeasureAsync(Guid interfaceGuid, CancellationToken ct = default)
    {
        const int probeCount = 4;
        var rtts = new List<double>(probeCount);
        int lost = 0;

        using var ping = new Ping();
        for (int i = 0; i < probeCount; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var reply = await ping.SendPingAsync("8.8.8.8", 1500);
                if (reply.Status == IPStatus.Success)
                    rtts.Add(reply.RoundtripTime);
                else
                    lost++;
            }
            catch
            {
                lost++;
            }

            if (i < probeCount - 1)
                await Task.Delay(50, ct);
        }

        double avgLatency = rtts.Count > 0 ? rtts.Average() : 0;
        double jitter = 0;
        if (rtts.Count > 1)
        {
            double sumDiff = 0;
            for (int i = 1; i < rtts.Count; i++)
                sumDiff += Math.Abs(rtts[i] - rtts[i - 1]);
            jitter = sumDiff / (rtts.Count - 1);
        }
        double lossPct = (lost * 100.0) / probeCount;

        return new NetworkStats
        {
            InterfaceGuid = interfaceGuid,
            Timestamp = DateTime.UtcNow,
            LatencyMs = avgLatency,
            JitterMs = jitter,
            PacketLossPct = lossPct,
        };
    }

    public async IAsyncEnumerable<ContractNetworkInterface> WatchAdapterChangesAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            var adapters = await GetAdaptersAsync(ct);
            foreach (var a in adapters) yield return a;
        }
    }

    public void SetUserAlias(Guid interfaceGuid, string alias)
    {
        if (string.IsNullOrWhiteSpace(alias))
            _userAliases.Remove(interfaceGuid);
        else
            _userAliases[interfaceGuid] = alias;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static Contracts.Models.NetworkInterfaceType MapType(System.Net.NetworkInformation.NetworkInterfaceType t) => t switch
    {
        System.Net.NetworkInformation.NetworkInterfaceType.Ethernet or
        System.Net.NetworkInformation.NetworkInterfaceType.GigabitEthernet or
        System.Net.NetworkInformation.NetworkInterfaceType.FastEthernetFx or
        System.Net.NetworkInformation.NetworkInterfaceType.FastEthernetT => Contracts.Models.NetworkInterfaceType.Ethernet,
        System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211 => Contracts.Models.NetworkInterfaceType.WiFi,
        System.Net.NetworkInformation.NetworkInterfaceType.Loopback => Contracts.Models.NetworkInterfaceType.Other,
        System.Net.NetworkInformation.NetworkInterfaceType.Ppp => Contracts.Models.NetworkInterfaceType.VPN,
        _ => Contracts.Models.NetworkInterfaceType.Unknown,
    };

    private static NetworkConnectionStatus MapStatus(OperationalStatus s) => s switch
    {
        OperationalStatus.Up => NetworkConnectionStatus.Connected,
        OperationalStatus.Dormant or OperationalStatus.Testing => NetworkConnectionStatus.Connecting,
        _ => NetworkConnectionStatus.Disconnected,
    };

    private static bool IsVirtualAdapter(NativeNetworkInterface iface)
    {
        var desc = iface.Description.ToLowerInvariant();
        return desc.Contains("virtual") || desc.Contains("hyper-v") ||
               desc.Contains("vmware") || desc.Contains("loopback") ||
               desc.Contains("tap") || desc.Contains("vpn") ||
               desc.Contains("wintun");
    }

    private static string FormatMac(byte[] bytes) =>
        bytes.Length == 0 ? string.Empty : string.Join(":", bytes.Select(b => b.ToString("X2")));

    private static int GetIfIndex(NativeNetworkInterface iface)
    {
        try { return iface.GetIPProperties().GetIPv4Properties().Index; }
        catch { }
        try { return iface.GetIPProperties().GetIPv6Properties().Index; }
        catch { return 0; }
    }

    public void Dispose() => _lock.Dispose();
}
