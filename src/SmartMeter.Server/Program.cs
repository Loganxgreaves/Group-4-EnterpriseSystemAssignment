using Microsoft.Extensions.Hosting;
using SmartMeter.Server.Configuration;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory   // read config from bin/, always
});

// builder.Configuration is already populated from appsettings.json + env vars
var config = ServerConfiguration.Load(builder.Configuration);

Console.WriteLine($"serving on {config.Server.BindAddress}:{config.Server.Port}");

var host = builder.Build();
await host.RunAsync();