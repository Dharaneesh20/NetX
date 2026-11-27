using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using NETX.App.ViewModels;
using NETX.Contracts.Models;
using NETX.Core;

namespace NETX.App.Views;

public sealed partial class ConfigurationPage : Page
{
    private CancellationTokenSource? _navCts;
    public ConfigurationViewModel ViewModel { get; private set; } = null!;

    public ConfigurationPage() { InitializeComponent(); }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _navCts?.Cancel();
        _navCts = new CancellationTokenSource();
        try
        {
            if (e.Parameter is IServiceProvider services)
                ViewModel = (ConfigurationViewModel)services.GetService(typeof(ConfigurationViewModel))!;
            DataContext = ViewModel;
            await ViewModel.LoadAsync(_navCts.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            NetxLogger.Error("ConfigurationPage", "Failed to load configuration", ex);
            if (ViewModel != null) ViewModel.StatusMessage = $"Load error: {ex.Message}";
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _navCts?.Cancel();
        base.OnNavigatedFrom(e);
    }

    private void NetworkCard_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Microsoft.UI.Xaml.FrameworkElement fe && fe.Tag is NetworkInterface iface)
            ViewModel.SelectedNetwork = iface;
    }

    private void AppListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is null) return;
        ViewModel.SelectedApps.Clear();
        foreach (var item in AppListView.SelectedItems.OfType<AppEntry>())
            ViewModel.SelectedApps.Add(item);
    }

    private void Filter_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (sender is Microsoft.UI.Xaml.FrameworkElement { Tag: string filter })
            ViewModel.SetFilterCommand.Execute(filter);
    }

    private void SelectAll_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) => AppListView.SelectAll();
    private void ClearSelection_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) => AppListView.SelectedItems.Clear();

    private async void SavePreset_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        try
        {
            var dialog = new ContentDialog
            {
                Title = "Save as Preset",
                Content = new TextBox { PlaceholderText = "Preset name…" },
                PrimaryButtonText = "Save",
                CloseButtonText = "Cancel",
                XamlRoot = XamlRoot
            };
            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary && dialog.Content is TextBox tb && !string.IsNullOrWhiteSpace(tb.Text))
                await ViewModel.SaveAsPresetAsync(tb.Text);
        }
        catch (Exception ex)
        {
            NetxLogger.Error("ConfigurationPage", "SavePreset failed", ex);
        }
    }
}
