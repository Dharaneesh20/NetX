using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NETX.Contracts.Models;
using NETX.Contracts.Services;
using System.Collections.ObjectModel;

namespace NETX.App.ViewModels;

public partial class MonitoringViewModel : ObservableObject
{
    private readonly INetworkDiscoveryService _networkSvc;
    private readonly INetxServiceClient _serviceClient;

    [ObservableProperty] private NetworkInterface? _selectedAdapter;
    [ObservableProperty] private double _currentLatencyMs;
    [ObservableProperty] private double _currentJitterMs;
    [ObservableProperty] private double _currentPacketLossPct;
    [ObservableProperty] private string _serviceTelemetryText = "Service: Checking…";
    [ObservableProperty] private bool _isMonitoring;

    public ObservableCollection<NetworkInterface> Adapters { get; } = [];
    public ObservableCollection<NetworkStatPoint> UploadHistory { get; } = [];
    public ObservableCollection<NetworkStatPoint> DownloadHistory { get; } = [];

    private CancellationTokenSource? _monitorCts;

    public MonitoringViewModel(INetworkDiscoveryService networkSvc, INetxServiceClient serviceClient)
    {
        _networkSvc = networkSvc;
        _serviceClient = serviceClient;
    }

    [RelayCommand]
    public async Task LoadAsync(CancellationToken ct = default)
    {
        var adapters = await _networkSvc.GetAdaptersAsync(ct);
        Adapters.Clear();
        foreach (var a in adapters.Where(a => a.ConnectionStatus == NetworkConnectionStatus.Connected))
            Adapters.Add(a);
        if (Adapters.Count > 0)
            SelectedAdapter = Adapters[0];
    }

    [RelayCommand]
    public void StartMonitoring()
    {
        if (IsMonitoring) return;
        IsMonitoring = true;
        _monitorCts?.Cancel();
        _monitorCts = new CancellationTokenSource();
        _ = MonitorLoopAsync(_monitorCts.Token);
    }

    [RelayCommand]
    public void StopMonitoring()
    {
        _monitorCts?.Cancel();
        IsMonitoring = false;
    }

    private async Task MonitorLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(1500, ct);
                var adapters = await _networkSvc.GetAdaptersAsync(ct);

                if (SelectedAdapter != null)
                {
                    var updated = adapters.FirstOrDefault(a => a.InterfaceGuid == SelectedAdapter.InterfaceGuid);
                    if (updated != null)
                    {
                        SelectedAdapter.UploadSpeedBps = updated.UploadSpeedBps;
                        SelectedAdapter.DownloadSpeedBps = updated.DownloadSpeedBps;
                        OnPropertyChanged(nameof(SelectedAdapter));

                        var ts = DateTime.Now;
                        while (UploadHistory.Count >= 60) UploadHistory.RemoveAt(0);
                        while (DownloadHistory.Count >= 60) DownloadHistory.RemoveAt(0);
                        UploadHistory.Add(new(ts, updated.UploadSpeedBps));
                        DownloadHistory.Add(new(ts, updated.DownloadSpeedBps));

                        // Measure latency, jitter & packet loss
                        var stats = await _networkSvc.MeasureAsync(updated.InterfaceGuid, ct);
                        CurrentLatencyMs = stats.LatencyMs;
                        CurrentJitterMs = stats.JitterMs;
                        CurrentPacketLossPct = stats.PacketLossPct;

                        var svc = await _serviceClient.GetStatusAsync(ct);
                        ServiceTelemetryText = svc switch
                        {
                            { IsRunning: true, KernelDriverLoaded: true } => $"WFP + Kernel Driver Active ({svc.ActiveRuleCount} rules)",
                            { IsRunning: true, WfpSessionActive: true } => $"WFP Filtering Active ({svc.ActiveWfpFilterCount} filters, no kernel driver)",
                            { IsRunning: true } => "Service Running (Un-elevated — WFP inactive)",
                            _ => "NETX.Service Offline"
                        };
                    }
                }
            }
            catch (OperationCanceledException) { break; }
            catch { /* continue */ }
        }
    }
}

public record NetworkStatPoint(DateTime Timestamp, double ValueBps);
