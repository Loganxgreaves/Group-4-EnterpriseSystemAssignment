using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Server;
using SmartMeter.Server.Configuration;
using SmartMeter.Server.Messaging;
using SmartMeter.Server.Security;

namespace SmartMeter.Server.Transport;

/// <summary>
/// The embedded MQTT broker
/// </summary>
public sealed class MeterBrokerHost : IAsyncDisposable
{
    private readonly MqttServer _server;
    private readonly ServerConfiguration _configuration;
    private readonly ApiKeyAuthenticator _authenticator;
    private readonly MeterSessionTracker _sessions;
    private readonly TopicRouter _router;
    private readonly ILogger<MeterBrokerHost> _logger;

    public MeterBrokerHost(
        MqttServer server,
        ServerConfiguration configuration,
        ApiKeyAuthenticator authenticator,
        MeterSessionTracker sessions,
        TopicRouter router,
        ILogger<MeterBrokerHost> logger)
    {
        _server = server ?? throw new ArgumentNullException(nameof(server));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _authenticator = authenticator ?? throw new ArgumentNullException(nameof(authenticator));
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _server.ValidatingConnectionAsync += OnValidatingConnectionAsync;
        _server.ClientConnectedAsync += OnClientConnectedAsync;
        _server.ClientDisconnectedAsync += OnClientDisconnectedAsync;
        _server.InterceptingPublishAsync += OnInterceptingPublishAsync;
    }

    public bool IsRunning => _server.IsStarted;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_server.IsStarted)
        {
            return;
        }

        await _server.StartAsync();

        _logger.LogInformation(
            "Meter broker listening on {BindAddress}:{Port}.",
            _configuration.Server.BindAddress,
            _configuration.Server.Port);
    }

    //Stops the server
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (!_server.IsStarted)
        {
            return;
        }

        await _server.StopAsync();

        _logger.LogInformation(
            "Meter broker stopped; {ConnectedCount} meter(s) were still connected.",
            _sessions.ConnectedCount);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _server.Dispose();
    }
    //Validates a connection to a meter
    private Task OnValidatingConnectionAsync(ValidatingConnectionEventArgs args)
    {
        var isMeterClient = string.Equals(args.ClientId, args.UserName, StringComparison.Ordinal);
        if (!isMeterClient || !_authenticator.Authenticate(args.ClientId, args.Password))
        {
            args.ReasonCode = MqttConnectReasonCode.BadUserNameOrPassword;
            args.ReasonString = "Meter credentials were refused";

            _logger.LogWarning(
                "Refused CONNECT from {Endpoint} for client {ClientId}: {Reason}.",
                args.RemoteEndPoint,
                args.ClientId,
                args.ReasonString);

            return Task.CompletedTask;
        }

        _logger.LogInformation(
            "Accepted CONNECT from {Endpoint} as meter {MeterId}.",
            args.RemoteEndPoint,
            args.ClientId);

        return Task.CompletedTask;
    }
    // What to do when client connects
    private Task OnClientConnectedAsync(ClientConnectedEventArgs args)
    {
        _sessions.Open(args.ClientId, args.ClientId, args.RemoteEndPoint?.ToString());

        _logger.LogInformation(
            "Meter {MeterId} connected from {Endpoint}; {ConnectedCount} meter(s) connected.",
            args.ClientId,
            args.RemoteEndPoint,
            _sessions.ConnectedCount);

        return Task.CompletedTask;
    }
    //What to do when a client disconnects
    private Task OnClientDisconnectedAsync(ClientDisconnectedEventArgs args)
    {
        var session = _sessions.Close(args.ClientId, args.ClientId);
        if (session is null)
        {
            return Task.CompletedTask;
        }

        if (args.DisconnectType == MqttClientDisconnectType.NotClean)
        {
            _logger.LogWarning(
                "Meter {MeterId} disconnected unexpectedly ({DisconnectType}); {ConnectedCount} meter(s) still connected.",
                session.MeterId,
                args.DisconnectType,
                _sessions.ConnectedCount);
        }
        else
        {
            _logger.LogInformation(
                "Meter {MeterId} disconnected ({DisconnectType}); {ConnectedCount} meter(s) still connected.",
                session.MeterId,
                args.DisconnectType,
                _sessions.ConnectedCount);
        }

        return Task.CompletedTask;
    }

    private async Task OnInterceptingPublishAsync(InterceptingPublishEventArgs args)
    {

        if (string.IsNullOrEmpty(args.ClientId))
        {
            return;
        }


        args.ProcessPublish = false;

        try
        {
            await _router.RouteAsync(
                args.ClientId,
                args.ApplicationMessage.Topic,
                args.ApplicationMessage.ConvertPayloadToString(),
                args.CancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            //Meter retry dont throw error here
            _logger.LogError(
                exception,
                "Routing a message from meter {MeterId} on {Topic} failed.",
                args.ClientId,
                args.ApplicationMessage.Topic);
        }
    }
}
