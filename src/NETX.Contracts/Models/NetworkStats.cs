namespace NETX.Contracts.Models;

public class NetworkStats
{
    public Guid InterfaceGuid { get; init; }
    public DateTime Timestamp { get; init; }
    public double UploadBps { get; set; }
    public double DownloadBps { get; set; }
    public double LatencyMs { get; set; }
    public double JitterMs { get; set; }
    public double PacketLossPct { get; set; }
    public long TotalBytesSent { get; set; }
    public long TotalBytesReceived { get; set; }
}

public class AppNetworkStats
{
    public string AppId { get; init; } = string.Empty;
    public Guid InterfaceGuid { get; init; }
    public double UploadBps { get; set; }
    public double DownloadBps { get; set; }
    public DateTime Timestamp { get; init; }
}
