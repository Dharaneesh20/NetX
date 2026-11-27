using Microsoft.Extensions.Hosting;
using Microsoft.UI.Xaml;
using NETX.Contracts.Services;
using NETX.Core;
using NETX.Storage;

namespace NETX.App;

public partial class App : Application
{
    public IHost? Host { get; set; }
    public string? StartupError { get; private set; }
    private MainWindow? _mainWindow;

    public App()
    {
        InitializeComponent();
        UnhandledException += OnAppUnhandledException;
    }

    private void OnAppUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        NetxLogger.Error("App.UnhandledException", e.Message, e.Exception);
        e.Handled = true;
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            NetxLogger.Info("App", "OnLaunched entered.");
            if (Host?.Services.GetService(typeof(IPresetRepository)) is SqlitePresetRepository repo)
            {
                try
                {
                    await repo.InitializeAsync();
                    NetxLogger.Info("App", "SQLite repository initialized.");
                }
                catch (Exception dbEx)
                {
                    StartupError = $"Database initialization failed: {dbEx.Message}";
                    NetxLogger.Error("App", "SQLite initialization failed", dbEx);
                }
            }

            _mainWindow = new MainWindow(Host!.Services, StartupError);
            _mainWindow.Activate();
            NetxLogger.Info("App", "MainWindow activated.");
        }
        catch (Exception ex)
        {
            NetxLogger.Error("App", "Fatal error during OnLaunched", ex);
        }
    }
}
