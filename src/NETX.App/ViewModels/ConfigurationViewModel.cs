using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NETX.Contracts.Models;
using NETX.Contracts.Services;
using System.Collections.ObjectModel;

namespace NETX.App.ViewModels;

public partial class ConfigurationViewModel : ObservableObject
{
    private readonly INetworkDiscoveryService _networkSvc;
    private readonly IAppDiscoveryService _appSvc;
    private readonly IPresetRepository _presetRepo;
    private readonly IRoutingEngine _routingEngine;

    [ObservableProperty] private bool _isLoading = true;
    [ObservableProperty] private NetworkInterface? _selectedNetwork;
    [ObservableProperty] private AppEntry? _selectedApp;
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _activeFilter = "All";
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _hasUnsavedChanges;

    public ObservableCollection<NetworkInterface> Adapters { get; } = [];
    public ObservableCollection<AppEntry> Apps { get; } = [];
    public ObservableCollection<AppEntry> FilteredApps { get; } = [];
    public ObservableCollection<AppEntry> SelectedApps { get; } = [];

    // Pending assignments (not yet applied/saved): AppId -> (InterfaceGuid, ExecutablePath)
    private readonly Dictionary<string, (Guid InterfaceGuid, string? ExecutablePath)> _pendingAssignments = new();

    public ConfigurationViewModel(
        INetworkDiscoveryService networkSvc,
        IAppDiscoveryService appSvc,
        IPresetRepository presetRepo,
        IRoutingEngine routingEngine)
    {
        _networkSvc = networkSvc;
        _appSvc = appSvc;
        _presetRepo = presetRepo;
        _routingEngine = routingEngine;
    }

    [RelayCommand]
    public async Task LoadAsync(CancellationToken ct = default)
    {
        IsLoading = true;
        try
        {
            var adapters = await _networkSvc.GetAdaptersAsync(ct);
            Adapters.Clear();
            foreach (var a in adapters) Adapters.Add(a);

            var apps = await _appSvc.ScanAsync(ct);
            await _appSvc.RefreshRunningStatusAsync(apps, ct);

            var activePreset = await _presetRepo.GetActiveAsync(ct);
            if (activePreset != null)
            {
                foreach (var rule in activePreset.Rules)
                {
                    var match = apps.FirstOrDefault(a => a.AppId == rule.AppId);
                    var iface = adapters.FirstOrDefault(a => a.InterfaceGuid == rule.InterfaceGuid);
                    if (match != null)
                    {
                        match.AssignedInterfaceGuid = rule.InterfaceGuid;
                        match.AssignedInterfaceDisplayName = iface?.DisplayName ?? "Unknown";
                        _pendingAssignments[match.AppId] = (rule.InterfaceGuid, match.ExecutablePath);
                    }
                }
            }

            Apps.Clear();
            foreach (var app in apps) Apps.Add(app);
            ApplyFilter();

            // Extract real icons in background without blocking initial UI render
            _ = ExtractIconsInBackgroundAsync(apps, ct);
        }
        finally { IsLoading = false; }
    }

    private async Task ExtractIconsInBackgroundAsync(IReadOnlyList<AppEntry> apps, CancellationToken ct)
    {
        foreach (var app in apps)
        {
            if (ct.IsCancellationRequested) break;
            if (!string.IsNullOrEmpty(app.CachedIconPath)) continue;
            var iconPath = await _appSvc.ExtractIconAsync(app, ct);
            if (!string.IsNullOrEmpty(iconPath))
                app.CachedIconPath = iconPath;
        }
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();
    partial void OnActiveFilterChanged(string value) => ApplyFilter();

    [RelayCommand]
    public void SetFilter(string filter) => ActiveFilter = filter;

    private void ApplyFilter()
    {
        var q = SearchQuery.Trim();
        FilteredApps.Clear();
        foreach (var app in Apps)
        {
            bool matchesSearch = string.IsNullOrEmpty(q) ||
                app.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (app.Publisher?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
            if (!matchesSearch) continue;

            bool matchesMode = ActiveFilter switch
            {
                "Running" => app.IsRunning,
                "Assigned" => app.AssignedInterfaceGuid.HasValue,
                "Unassigned" => !app.AssignedInterfaceGuid.HasValue,
                _ => true
            };
            if (matchesMode)
                FilteredApps.Add(app);
        }
    }

    [RelayCommand]
    public void AssignSelectedApps()
    {
        if (SelectedNetwork is null)
        {
            StatusMessage = "Select a target network adapter first.";
            return;
        }
        if (SelectedApps.Count == 0)
        {
            StatusMessage = "Select one or more applications first.";
            return;
        }
        foreach (var app in SelectedApps)
        {
            app.AssignedInterfaceGuid = SelectedNetwork.InterfaceGuid;
            app.AssignedInterfaceDisplayName = SelectedNetwork.DisplayName;
            app.RoutingState = SelectedNetwork.ConnectionStatus == NetworkConnectionStatus.Connected
                ? RoutingEnforcementState.Pending
                : RoutingEnforcementState.NetworkDisconnected;
            _pendingAssignments[app.AppId] = (SelectedNetwork.InterfaceGuid, app.ExecutablePath);
        }
        HasUnsavedChanges = true;
        StatusMessage = SelectedNetwork.ConnectionStatus == NetworkConnectionStatus.Connected
            ? $"Pending: {SelectedApps.Count} app(s) → {SelectedNetwork.DisplayName}. Click Apply Now or Save."
            : $"⚠ {SelectedNetwork.DisplayName} is disconnected. Assignment marked NetworkDisconnected.";
        ApplyFilter();
    }

    [RelayCommand]
    public void RemoveSelectedAssignments()
    {
        if (SelectedApps.Count == 0) return;
        foreach (var app in SelectedApps)
        {
            app.AssignedInterfaceGuid = null;
            app.AssignedInterfaceDisplayName = null;
            app.RoutingState = RoutingEnforcementState.Unassigned;
            _pendingAssignments.Remove(app.AppId);
        }
        HasUnsavedChanges = true;
        StatusMessage = $"Removed assignments for {SelectedApps.Count} app(s) (pending apply).";
        ApplyFilter();
    }

    [RelayCommand]
    public async Task DiscardChangesAsync(CancellationToken ct = default)
    {
        _pendingAssignments.Clear();
        HasUnsavedChanges = false;
        StatusMessage = "Pending changes discarded.";
        await LoadAsync(ct);
    }

    [RelayCommand]
    public async Task ApplyNowAsync(CancellationToken ct = default)
    {
        StatusMessage = "Sending rules to NETX.Service…";
        var rules = _pendingAssignments.Select(kv => new RoutingRule
        {
            AppId = kv.Key,
            InterfaceGuid = kv.Value.InterfaceGuid,
            ExecutablePath = kv.Value.ExecutablePath,
            Action = RuleAction.Route,
        }).ToList();

        try
        {
            await _routingEngine.ApplyRulesAsync(rules, ct);
            foreach (var app in Apps)
            {
                if (_pendingAssignments.ContainsKey(app.AppId))
                    app.RoutingState = RoutingEnforcementState.VerifiedEnforced;
            }
            HasUnsavedChanges = false;
            StatusMessage = $"✓ Enforced {rules.Count} rule(s) via NETX.Service WFP session. Restart apps with active sockets to apply.";
        }
        catch (Exception ex)
        {
            bool offline = ex.Message.Contains("not reachable", StringComparison.OrdinalIgnoreCase)
                        || ex.Message.Contains("offline", StringComparison.OrdinalIgnoreCase);
            foreach (var app in Apps)
            {
                if (_pendingAssignments.ContainsKey(app.AppId))
                    app.RoutingState = offline
                        ? RoutingEnforcementState.ServiceUnavailable
                        : RoutingEnforcementState.Failed;
            }
            StatusMessage = $"⚠ Not enforced: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task SaveAsPresetAsync(string presetName, CancellationToken ct = default)
    {
        var preset = new Preset
        {
            Name = presetName,
            Description = $"Custom preset created {DateTime.Now:g}",
            Rules = _pendingAssignments.Select(kv => new RoutingRule
            {
                AppId = kv.Key,
                InterfaceGuid = kv.Value.InterfaceGuid,
                ExecutablePath = kv.Value.ExecutablePath,
            }).ToList()
        };
        await _presetRepo.CreateAsync(preset, ct);
        HasUnsavedChanges = false;
        StatusMessage = $"Preset '{presetName}' saved with {preset.Rules.Count} rule(s).";
    }
}
