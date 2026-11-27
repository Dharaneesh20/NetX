using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NETX.Contracts.Models;
using NETX.Contracts.Services;
using System.Collections.ObjectModel;

namespace NETX.App.ViewModels;

public partial class DashboardViewModel : ObservableObject
{
    private readonly INetworkDiscoveryService _networkSvc;
    private readonly IAppDiscoveryService _appSvc;
    private readonly IPresetRepository _presetRepo;
    private readonly INetxServiceClient _serviceClient;

    [ObservableProperty] private bool _isLoading = true;
    [ObservableProperty] private string _loadingStatus = "Discovering network adapters…";
    [ObservableProperty] private Preset? _activePreset;
    [ObservableProperty] private int _totalApps;
    [ObservableProperty] private int _assignedApps;
    [ObservableProperty] private int _unassignedApps;
    [ObservableProperty] private int _connectedNetworks;
    [ObservableProperty] private string _serviceStatusText = "NETX.Service: Checking…";

    public ObservableCollection<NetworkInterface> Adapters { get; } = [];
    public ObservableCollection<AppEntry> AssignedAppEntries { get; } = [];

    public DashboardViewModel(
        INetworkDiscoveryService networkSvc,
        IAppDiscoveryService appSvc,
        IPresetRepository presetRepo,
        INetxServiceClient serviceClient)
    {
        _networkSvc = networkSvc;
        _appSvc = appSvc;
        _presetRepo = presetRepo;
        _serviceClient = serviceClient;
    }

    [RelayCommand]
    public async Task LoadAsync(CancellationToken ct = default)
    {
        IsLoading = true;
        try
        {
            LoadingStatus = "Checking NETX.Service…";
            var svcStatus = await _serviceClient.GetStatusAsync(ct);
            ServiceStatusText = svcStatus switch
            {
                { IsRunning: true, WfpSessionActive: true } => $"NETX.Service: Active ({svcStatus.ActiveWfpFilterCount} WFP filters)",
                { IsRunning: true, IsElevated: false } => "NETX.Service: Running (Un-elevated — WFP inactive)",
                _ => "NETX.Service: Offline (Start service with admin rights for WFP enforcement)"
            };

            LoadingStatus = "Discovering network adapters…";
            var adapters = await _networkSvc.GetAdaptersAsync(ct);
            Adapters.Clear();
            foreach (var a in adapters.Where(a => a.ConnectionStatus == NetworkConnectionStatus.Connected))
                Adapters.Add(a);
            ConnectedNetworks = Adapters.Count;

            LoadingStatus = "Loading active preset…";
            ActivePreset = await _presetRepo.GetActiveAsync(ct);

            LoadingStatus = "Discovering applications…";
            var apps = await _appSvc.ScanAsync(ct);
            TotalApps = apps.Count;

            if (ActivePreset != null)
            {
                var assignedIds = ActivePreset.Rules.Select(r => r.AppId).ToHashSet();
                var assigned = apps.Where(a => assignedIds.Contains(a.AppId)).ToList();
                AssignedApps = assigned.Count;
                UnassignedApps = TotalApps - AssignedApps;

                AssignedAppEntries.Clear();
                foreach (var app in assigned.Take(10))
                {
                    var rule = ActivePreset.Rules.FirstOrDefault(r => r.AppId == app.AppId);
                    if (rule != null)
                    {
                        var iface = adapters.FirstOrDefault(a => a.InterfaceGuid == rule.InterfaceGuid);
                        app.AssignedInterfaceDisplayName = iface?.DisplayName ?? "Unknown";
                    }
                    AssignedAppEntries.Add(app);
                }
            }
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    public async Task RefreshNetworkStatsAsync(CancellationToken ct = default)
    {
        var adapters = await _networkSvc.GetAdaptersAsync(ct);
        for (int i = 0; i < Adapters.Count; i++)
        {
            var updated = adapters.FirstOrDefault(a => a.InterfaceGuid == Adapters[i].InterfaceGuid);
            if (updated != null)
            {
                Adapters[i] = updated;
            }
        }
    }
}
