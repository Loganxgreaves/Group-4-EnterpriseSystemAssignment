using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartMeter.Server;
using SmartMeter.Server.Configuration;
using SmartMeter.Server.Messaging;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory   // read config from bin/, always
});

// builder.Configuration is already populated from appsettings.json + environment variables.
var configuration = ServerConfiguration.Load(builder.Configuration);

builder.Services.AddSingleton(configuration);


builder.Services.AddSingleton(serviceProvider => ServerComposition.Create(
    configuration,
    Array.Empty<IInboundHandler>(),
    serviceProvider.GetRequiredService<ILoggerFactory>()));
builder.Services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<ServerComposition>());

using var host = builder.Build();
await host.RunAsync();
