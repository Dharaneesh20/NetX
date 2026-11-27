namespace NETX.Contracts.Models;

/// <summary>Represents a discovered network interface adapter.</summary>
public class NetworkInterface
{
    public Guid InterfaceGuid { get; init; }
    public int InterfaceIndex { get; init; }
    public ulong InterfaceLuid { get; init; }
    public string AdapterName { get; init; } = string.Empty;
    public string FriendlyName { get; init; } = string.Empty;
    public string UserAlias { get; set; } = string.Empty;      // user-editable rename
    public string Description { get; init; } = string.Empty;
    public string? MacAddress { get; init; }
    public List<string> IPv4Addresses { get; init; } = [];
    public List<string> IPv6Addresses { get; init; } = [];
    public string? DefaultGateway { get; init; }
    public List<string> DnsServers { get; init; } = [];
    public NetworkInterfaceType InterfaceType { get; init; }
    public NetworkConnectionStatus ConnectionStatus { get; init; }
    public NetworkCategory NetworkCategory { get; init; }
    public long LinkSpeedBps { get; init; }
    public bool IsVirtual { get; init; }
    public double UploadSpeedBps { get; set; }
    public double DownloadSpeedBps { get; set; }
    public int AssignedAppCount { get; set; }

    public string DisplayName => !string.IsNullOrWhiteSpace(UserAlias) ? UserAlias : FriendlyName;
    public string PrimaryIPv4 => IPv4Addresses.FirstOrDefault() ?? "–";
    public string PrimaryIPv6 => IPv6Addresses.FirstOrDefault() ?? "–";
    public string PrimaryDns => DnsServers.FirstOrDefault() ?? "–";
    public string GatewayDisplay => string.IsNullOrWhiteSpace(DefaultGateway) ? "–" : DefaultGateway;
}

public enum NetworkInterfaceType
{
    Unknown,
    Ethernet,
    WiFi,
    VPN,
    UsbTethering,
    Loopback,
    Virtual,
    Other
}

public enum NetworkConnectionStatus
{
    Disconnected,
    Connected,
    Connecting,
    Authenticating,
    MediaDisconnected
}

public enum NetworkCategory
{
    Unknown,
    Public,
    Private,
    Domain
}
