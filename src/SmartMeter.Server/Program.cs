using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartMeter.Server;
using SmartMeter.Server.Configuration;
using SmartMeter.Server.Domain;
using SmartMeter.Server.Messaging;
using SmartMeter.Server.Storage;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory   // read config from bin/, always
});

var configuration = ServerConfiguration.Load(builder.Configuration);

var billing = builder.Configuration.GetSection("Billing").Get<BillingOptions>()
              ?? throw new InvalidOperationException("No 'Billing' section in appsettings.json.");

// One store implements all three repository interfaces so they must share the same instance.
var store = new InMemoryRepositories();

builder.Services.AddSingleton(configuration);
builder.Services.AddSingleton<IMeterRepository>(store);
builder.Services.AddSingleton<IMeterReadingRepository>(store);
builder.Services.AddSingleton<IReadingOutcomeRepository>(store);
builder.Services.AddSingleton(billing);

builder.Services.AddSingleton<IBillingService>(serviceProvider => new BillingService(billing, TimeProvider.System));

builder.Services.AddSingleton(serviceProvider => ServerComposition.Create(
    configuration,
    publisher => new IInboundHandler[]
    {
        new MeterReadingHandler(
            publisher,
            serviceProvider.GetRequiredService<IBillingService>(),
            serviceProvider.GetRequiredService<IMeterRepository>(),
            serviceProvider.GetRequiredService<IMeterReadingRepository>(),
            serviceProvider.GetRequiredService<IReadingOutcomeRepository>(),
            serviceProvider.GetRequiredService<ILogger<MeterReadingHandler>>()),
        new BillGetHandler(
            serviceProvider.GetRequiredService<IReadingOutcomeRepository>(),
            serviceProvider.GetRequiredService<ILogger<BillGetHandler>>(),
            publisher),
        new MeterStatusHandler(
            serviceProvider.GetRequiredService<ILogger<MeterStatusHandler>>())
    },
    serviceProvider.GetRequiredService<ILoggerFactory>(),
    meters: store,
    readings: store));
builder.Services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<ServerComposition>());

using var host = builder.Build();
await host.RunAsync();
