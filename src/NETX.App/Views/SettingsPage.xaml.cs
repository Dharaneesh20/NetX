using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using NETX.App.ViewModels;
using NETX.Core;

namespace NETX.App.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; private set; } = null!;
    public SettingsPage() { InitializeComponent(); }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        try
        {
            if (e.Parameter is IServiceProvider services)
                ViewModel = (SettingsViewModel)services.GetService(typeof(SettingsViewModel))!;
            DataContext = ViewModel;
            ViewModel.LoadCommand.Execute(null);
        }
        catch (Exception ex)
        {
            NetxLogger.Error("SettingsPage", "Failed to load settings", ex);
        }
    }
}
