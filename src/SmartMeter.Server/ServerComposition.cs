using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MQTTnet.Server;
using SmartMeter.Server.Configuration;
using SmartMeter.Server.Domain;
using SmartMeter.Server.Messaging;
using SmartMeter.Server.Security;
using SmartMeter.Server.Storage;
using SmartMeter.Server.Transport;

namespace SmartMeter.Server;

/// <summary>
/// The composition root fits all the other parts together
/// </summary>
public sealed class ServerComposition : IHostedService, IAsyncDisposable
{
    private readonly MeterBrokerHost _broker;
    private readonly IMeterRepository? _meters;
    private readonly ILogger<ServerComposition> _logger;

    private ServerComposition(
        MeterBrokerHost broker,
        ServerConfiguration configuration,
        MeterSessionTracker sessions,
        IMeterRepository? meters,
        ILogger<ServerComposition> logger)
    {
        _broker = broker;
        Configuration = configuration;
        Sessions = sessions;
        _meters = meters;
        _logger = logger;
    }

    public ServerConfiguration Configuration { get; }

    public MeterSessionTracker Sessions { get; }

    public MeterBrokerHost Broker => _broker;

    /// <summary>
    /// Builds a runnable edge. <paramref name="handlers"/> is empty until the P3/P4 handlers land;
    /// the router still answers unknown topics, so an empty set is a valid server, not a broken one.
    /// </summary>
    public static ServerComposition Create(
        ServerConfiguration configuration,
        IEnumerable<IInboundHandler> handlers,
        ILoggerFactory loggerFactory) =>
        Create(configuration, _ => handlers, loggerFactory);

    public static ServerComposition Create(
        ServerConfiguration configuration,
        Func<IMeterPublisher, IEnumerable<IInboundHandler>> handlers,
        ILoggerFactory loggerFactory,
        IMeterRepository? meters = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(handlers);
        ArgumentNullException.ThrowIfNull(loggerFactory);

        var factory = new MqttServerFactory();
        var bindAddress = IPAddress.Parse(configuration.Server.BindAddress);

        var optionsBuilder = factory
            .CreateServerOptionsBuilder()
            .WithDefaultEndpoint()
            .WithDefaultEndpointBoundIPAddress(bindAddress)
            .WithDefaultEndpointPort(configuration.Server.Port);

        if (bindAddress.AddressFamily == AddressFamily.InterNetwork && IPAddress.IsLoopback(bindAddress))
        {
            optionsBuilder = optionsBuilder.WithDefaultEndpointBoundIPV6Address(IPAddress.IPv6Loopback);
        }

        var options = optionsBuilder.Build();

        var server = factory.CreateMqttServer(options);

        var publisher = new MqttMessagePublisher(
            server,
            loggerFactory.CreateLogger<MqttMessagePublisher>());

        var router = new TopicRouter(
            handlers(publisher),
            publisher,
            loggerFactory.CreateLogger<TopicRouter>());

        var authenticator = new ApiKeyAuthenticator(new ApiKeyHasher(), configuration.Meters);
        var sessions = new MeterSessionTracker();

        var broker = new MeterBrokerHost(
            server,
            configuration,
            authenticator,
            sessions,
            router,
            loggerFactory.CreateLogger<MeterBrokerHost>());

        return new ServerComposition(
            broker,
            configuration,
            sessions,
            meters,
            loggerFactory.CreateLogger<ServerComposition>());
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_meters is not null)
        {
            // Temporary!! the credentials file is the only place a meter exists today. #17's
            // seed data replaces this with meters, prior readings and tariffs.
            foreach (var credential in Configuration.Meters)
            {
                await _meters.SaveAsync(
                    new Meter(credential.MeterId, credential.TariffPlanId),
                    cancellationToken);
            }
        }

        await _broker.StartAsync(cancellationToken);

        _logger.LogInformation(
            "Serving meters on {BindAddress}:{Port} with {MeterCount} configured credential(s).",
            Configuration.Server.BindAddress,
            Configuration.Server.Port,
            Configuration.Meters.Count);
    }

    public Task StopAsync(CancellationToken cancellationToken) => _broker.StopAsync(cancellationToken);

    public ValueTask DisposeAsync() => _broker.DisposeAsync();
}
