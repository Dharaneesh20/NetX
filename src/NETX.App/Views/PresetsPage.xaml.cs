using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using NETX.App.ViewModels;
using NETX.Contracts.Models;
using NETX.Core;

namespace NETX.App.Views;

public sealed partial class PresetsPage : Page
{
    private CancellationTokenSource? _navCts;
    public PresetsViewModel ViewModel { get; private set; } = null!;
    public PresetsPage() { InitializeComponent(); }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _navCts?.Cancel();
        _navCts = new CancellationTokenSource();
        try
        {
            if (e.Parameter is IServiceProvider services)
                ViewModel = (PresetsViewModel)services.GetService(typeof(PresetsViewModel))!;
            DataContext = ViewModel;
            await ViewModel.LoadAsync(_navCts.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            NetxLogger.Error("PresetsPage", "Failed to load presets", ex);
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _navCts?.Cancel();
        base.OnNavigatedFrom(e);
    }

    private async void ActivatePreset_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement { Tag: Preset preset })
                await ViewModel.ActivatePresetCommand.ExecuteAsync(preset);
        }
        catch (Exception ex) { NetxLogger.Error("PresetsPage", "ActivatePreset failed", ex); }
    }

    private async void DuplicatePreset_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement { Tag: Preset preset })
                await ViewModel.DuplicatePresetCommand.ExecuteAsync(preset);
        }
        catch (Exception ex) { NetxLogger.Error("PresetsPage", "DuplicatePreset failed", ex); }
    }

    private async void DeletePreset_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement { Tag: Preset preset })
                await ViewModel.DeletePresetCommand.ExecuteAsync(preset);
        }
        catch (Exception ex) { NetxLogger.Error("PresetsPage", "DeletePreset failed", ex); }
    }
}
