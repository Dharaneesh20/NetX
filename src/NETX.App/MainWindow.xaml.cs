using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NETX.App.ViewModels;
using NETX.App.Views;
using NETX.Core;
using Windows.Graphics;

namespace NETX.App;

public sealed partial class MainWindow : Window
{
    private readonly IServiceProvider _services;
    public MainWindowViewModel ViewModel { get; }

    public MainWindow(IServiceProvider services, string? startupError = null)
    {
        _services = services;
        ViewModel = (MainWindowViewModel)services.GetService(typeof(MainWindowViewModel))!;
        InitializeComponent();
        SetupWindow();

        if (!string.IsNullOrWhiteSpace(startupError))
        {
            GlobalErrorBar.Message = startupError;
            GlobalErrorBar.IsOpen = true;
        }
    }

    private void SetupWindow()
    {
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarArea);
        Title = "NETX – Network Router";

        try
        {
            if (MicaController.IsSupported())
                SystemBackdrop = new MicaBackdrop { Kind = MicaKind.BaseAlt };
            else if (DesktopAcrylicController.IsSupported())
                SystemBackdrop = new DesktopAcrylicBackdrop();
        }
        catch (Exception ex)
        {
            NetxLogger.Warn("MainWindow", $"SystemBackdrop unavailable: {ex.Message}");
        }

        var appWindow = AppWindow;
        appWindow.Resize(new SizeInt32(1280, 820));
        appWindow.Title = "NETX";

        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            var tb = appWindow.TitleBar;
            tb.ButtonBackgroundColor = Colors.Transparent;
            tb.ButtonInactiveBackgroundColor = Colors.Transparent;
            tb.ButtonForegroundColor = Colors.White;
            tb.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(40, 255, 255, 255);
            tb.ButtonPressedBackgroundColor = Windows.UI.Color.FromArgb(20, 255, 255, 255);
        }
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is not string tag) return;

        Type? pageType = tag switch
        {
            "Dashboard"     => typeof(DashboardPage),
            "Configuration" => typeof(ConfigurationPage),
            "Presets"       => typeof(PresetsPage),
            "Monitoring"    => typeof(MonitoringPage),
            "Settings"      => typeof(SettingsPage),
            _ => null
        };

        if (pageType is null || ContentFrame.CurrentSourcePageType == pageType)
            return;

        try
        {
            NetxLogger.Info("Navigation", $"Navigating to {tag}");
            ContentFrame.Navigate(pageType, _services);
        }
        catch (Exception ex)
        {
            NetxLogger.Error("Navigation", $"Failed to navigate to {tag}", ex);
            GlobalErrorBar.Message = $"Navigation to {tag} failed: {ex.Message}";
            GlobalErrorBar.IsOpen = true;
        }
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (NavView.SelectedItem is null && NavView.MenuItems.Count > 0)
            {
                // Setting SelectedItem triggers NavView_SelectionChanged once
                NavView.SelectedItem = NavView.MenuItems[0];
            }
        }
        catch (Exception ex)
        {
            NetxLogger.Error("MainWindow", "Error during MainWindow_Loaded", ex);
        }
    }
}
