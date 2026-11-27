using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using NETX.ApplicationDiscovery;
using NETX.Contracts.Services;
using NETX.Core;
using NETX.Network;
using NETX.Routing;
using NETX.Storage;

namespace NETX.App;

/// <summary>Application entry point with DI host setup and crash logging.</summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            NetxLogger.Error("AppDomain", $"Unhandled exception (Terminating={e.IsTerminating})", e.ExceptionObject as Exception);

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            NetxLogger.Error("TaskScheduler", "Unobserved task exception", e.Exception);
            e.SetObserved();
        };

        NetxLogger.Info("Program", "NETX starting up…");
        WinRT.ComWrappersSupport.InitializeComWrappers();

        var host = Host.CreateDefaultBuilder(args)
            .ConfigureServices(ConfigureServices)
            .Build();

        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(
                DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);

            var app = host.Services.GetRequiredService<App>();
            app.Host = host;
            NetxLogger.Info("Program", "WinUI Application instance created.");
        });
    }

    private static void ConfigureServices(HostBuilderContext ctx, IServiceCollection services)
    {
        services.AddSingleton<INetworkDiscoveryService, WindowsNetworkDiscoveryService>();
        services.AddSingleton<IAppDiscoveryService, WindowsAppDiscoveryService>();
        services.AddSingleton<IPresetRepository, SqlitePresetRepository>();
        services.AddSingleton<INetxServiceClient, IpcNetxServiceClient>();
        services.AddSingleton<IRoutingEngine, UserModeRoutingEngine>();

        services.AddSingleton<App>();

        services.AddTransient<ViewModels.MainWindowViewModel>();
        services.AddTransient<ViewModels.DashboardViewModel>();
        services.AddTransient<ViewModels.ConfigurationViewModel>();
        services.AddTransient<ViewModels.PresetsViewModel>();
        services.AddTransient<ViewModels.MonitoringViewModel>();
        services.AddTransient<ViewModels.SettingsViewModel>();
    }
}
