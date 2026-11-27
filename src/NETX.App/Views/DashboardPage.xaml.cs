using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using NETX.App.ViewModels;
using NETX.Core;

namespace NETX.App.Views;

public sealed partial class DashboardPage : Page
{
    private CancellationTokenSource? _navCts;
    public DashboardViewModel ViewModel { get; private set; } = null!;

    public DashboardPage() { InitializeComponent(); }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _navCts?.Cancel();
        _navCts = new CancellationTokenSource();
        try
        {
            if (e.Parameter is IServiceProvider services)
                ViewModel = (DashboardViewModel)services.GetService(typeof(DashboardViewModel))!;
            DataContext = ViewModel;
            await ViewModel.LoadAsync(_navCts.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            NetxLogger.Error("DashboardPage", "Failed to load dashboard", ex);
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _navCts?.Cancel();
        base.OnNavigatedFrom(e);
    }
}
