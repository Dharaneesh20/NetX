using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NETX.Contracts.Models;
using NETX.Contracts.Services;
using System.Collections.ObjectModel;

namespace NETX.App.ViewModels;

public partial class PresetsViewModel : ObservableObject
{
    private readonly IPresetRepository _presetRepo;
    private readonly IRoutingEngine _routingEngine;
    private readonly INetworkDiscoveryService _networkSvc;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private Preset? _selectedPreset;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public ObservableCollection<Preset> Presets { get; } = [];

    public PresetsViewModel(
        IPresetRepository presetRepo,
        IRoutingEngine routingEngine,
        INetworkDiscoveryService networkSvc)
    {
        _presetRepo = presetRepo;
        _routingEngine = routingEngine;
        _networkSvc = networkSvc;
    }

    [RelayCommand]
    public async Task LoadAsync(CancellationToken ct = default)
    {
        IsLoading = true;
        try
        {
            var all = await _presetRepo.GetAllAsync(ct);
            Presets.Clear();
            foreach (var p in all) Presets.Add(p);
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    public async Task ActivatePresetAsync(Preset preset, CancellationToken ct = default)
    {
        StatusMessage = $"Activating preset '{preset.Name}'…";
        IsLoading = true;
        var previousActive = Presets.FirstOrDefault(p => p.IsActive);
        try
        {
            // Validate network assignments
            var adapters = await _networkSvc.GetAdaptersAsync(ct);
            var availableGuids = adapters
                .Where(a => a.ConnectionStatus == NetworkConnectionStatus.Connected)
                .Select(a => a.InterfaceGuid)
                .ToHashSet();

            var missingInterfaces = preset.Rules
                .Select(r => r.InterfaceGuid)
                .Distinct()
                .Where(g => !availableGuids.Contains(g))
                .ToList();

            if (missingInterfaces.Any())
            {
                StatusMessage = $"⚠ {missingInterfaces.Count} interface(s) in '{preset.Name}' are disconnected.";
            }

            try
            {
                await _routingEngine.ApplyRulesAsync(preset.Rules, ct);
                await _presetRepo.SetActiveAsync(preset.Id, ct);
                foreach (var p in Presets) p.IsActive = p.Id == preset.Id;
                StatusMessage = missingInterfaces.Any()
                    ? StatusMessage
                    : $"✓ Preset '{preset.Name}' is active and enforced.";
            }
            catch (Exception ex)
            {
                // Transactional rollback: keep previous active preset in DB
                if (previousActive != null)
                    await _presetRepo.SetActiveAsync(previousActive.Id, ct);
                else
                    await _presetRepo.ClearActiveAsync(ct);

                foreach (var p in Presets) p.IsActive = previousActive != null && p.Id == previousActive.Id;
                StatusMessage = $"⚠ Activation failed and rolled back: {ex.Message}";
            }
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    public async Task DeactivateAsync(CancellationToken ct = default)
    {
        await _presetRepo.ClearActiveAsync(ct);
        await _routingEngine.ClearAllRulesAsync(ct);
        foreach (var p in Presets) p.IsActive = false;
        StatusMessage = "All routing rules cleared.";
    }

    [RelayCommand]
    public async Task DeletePresetAsync(Preset preset, CancellationToken ct = default)
    {
        if (preset.IsBuiltIn) return;
        await _presetRepo.DeleteAsync(preset.Id, ct);
        Presets.Remove(preset);
    }

    [RelayCommand]
    public async Task DuplicatePresetAsync(Preset preset, CancellationToken ct = default)
    {
        var copy = new Preset
        {
            Name = preset.Name + " (Copy)",
            Description = preset.Description,
            IconGlyph = preset.IconGlyph,
            Rules = preset.Rules.Select(r => new RoutingRule
            {
                AppId = r.AppId, InterfaceGuid = r.InterfaceGuid, Action = r.Action
            }).ToList()
        };
        var saved = await _presetRepo.CreateAsync(copy, ct);
        Presets.Add(saved);
    }
}
