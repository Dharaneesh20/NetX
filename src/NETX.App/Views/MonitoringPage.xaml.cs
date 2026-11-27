using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using NETX.App.ViewModels;
using NETX.Core;

namespace NETX.App.Views;

public sealed partial class MonitoringPage : Page
{
    private CancellationTokenSource? _navCts;
    public MonitoringViewModel ViewModel { get; private set; } = null!;
    public MonitoringPage() { InitializeComponent(); }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _navCts?.Cancel();
        _navCts = new CancellationTokenSource();
        try
        {
            if (e.Parameter is IServiceProvider services)
                ViewModel = (MonitoringViewModel)services.GetService(typeof(MonitoringViewModel))!;
            DataContext = ViewModel;
            await ViewModel.LoadAsync(_navCts.Token);
            ViewModel.StartMonitoringCommand.Execute(null);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            NetxLogger.Error("MonitoringPage", "Failed to load monitoring", ex);
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _navCts?.Cancel();
        ViewModel?.StopMonitoringCommand.Execute(null);
        base.OnNavigatedFrom(e);
    }
}
