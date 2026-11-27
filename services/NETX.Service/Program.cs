using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NETX.Service;

var host = Host.CreateDefaultBuilder(args)
    .UseWindowsService(opts => opts.ServiceName = "NETXService")
    .ConfigureServices(services =>
    {
        services.AddHostedService<NETXBackgroundService>();
    })
    .Build();

await host.RunAsync();
