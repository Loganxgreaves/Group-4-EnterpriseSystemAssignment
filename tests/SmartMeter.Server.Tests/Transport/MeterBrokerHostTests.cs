using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using MQTTnet;
using MQTTnet.Protocol;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using SmartMeter.Server;
using SmartMeter.Server.Configuration;
using SmartMeter.Server.Messaging;
using SmartMeter.Server.Security;
using SmartMeter.Server.Transport;
using Xunit;

namespace SmartMeter.Server.Tests.Transport;

/// <summary>
/// The F2 gate: a real MQTT client on loopback is admitted with the right key and refused during CONNECT
/// with the wrong one, so a refused meter never gets a session.
/// </summary>
public sealed class MeterBrokerHostTests : IAsyncLifetime
{
    private readonly RecordingHandler _handler = new();
    private ServerComposition _composition = null!;
    private int _port;

    public async Task InitializeAsync()
    {
        _port = GetFreePort();
        _composition = ServerComposition.Create(ConfigurationFor(_port), new[] { _handler }, NullLoggerFactory.Instance);
        await _composition.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync() => await _composition.DisposeAsync();

    [Fact]
    public async Task AdmitsAMeterWithTheRightKeyAndTracksItsSession()
    {
        using var client = await ConnectAsync("MTR-0001", "demo-key-0001");

        Assert.True(await WaitUntilAsync(() => _composition.Sessions.IsConnected("MTR-0001")));
        Assert.Equal(1, _composition.Sessions.ConnectedCount);
    }

    [Fact]
    public async Task RoutesAReadingFromAConnectedMeterToItsHandler()
    {
        using var client = await ConnectAsync("MTR-0001", "demo-key-0001");

        await client.PublishStringAsync(
            MeterTopics.GetStringForReadingByMeterId("MTR-0001"),
            "{\"sequence\":1}",
            MqttQualityOfServiceLevel.AtLeastOnce);

        var (context, payload) = await _handler.NextMessage().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("MTR-0001", context.MeterId);
        Assert.Equal(MeterTopicKind.Reading, context.Kind);
        Assert.Equal("{\"sequence\":1}", payload);
    }

    [Fact]
    public async Task RefusesAWrongKeyDuringConnectAndKeepsNoSession()
    {
        Assert.True(await TryConnectAsync("MTR-0001", "not-the-key"));

        Assert.False(_composition.Sessions.IsConnected("MTR-0001"));
        Assert.Equal(0, _composition.Sessions.ConnectedCount);
    }

    [Fact]
    public async Task RefusesAMeterThatIsNotConfigured()
    {
        Assert.True(await TryConnectAsync("MTR-0099", "demo-key-0001"));

        Assert.Equal(0, _composition.Sessions.ConnectedCount);
    }

    [Fact]
    public async Task AnswersAPublishOnAnotherMetersTopicWithNotAuthorised()
    {
        using var client = await ConnectAsync("MTR-0001", "demo-key-0001");
        var errors = new ErrorCollector();
        await errors.SubscribeAsync(client, "MTR-0001");

        await client.PublishStringAsync(
            MeterTopics.GetStringForReadingByMeterId("MTR-0002"),
            "{}",
            MqttQualityOfServiceLevel.AtLeastOnce);

        var error = await errors.NextAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("NOT_AUTHORISED", error.Code);
        Assert.Empty(_handler.Messages);
    }

    [Fact]
    public async Task StoppingTheBrokerReleasesThePort()
    {
        await _composition.StopAsync(CancellationToken.None);

        Assert.False(_composition.Broker.IsRunning);
        using var listener = new TcpListener(IPAddress.Loopback, _port);
        listener.Start();
    }

    [Fact]
    public async Task AReconnectedMeterIsStillConnectedAfterItsOldConnectionCloses()
    {
        using var first = await ConnectAsync("MTR-0001", "demo-key-0001");
        await Task.Delay(100);
        Assert.True(_composition.Sessions.IsConnected("MTR-0001"));

        using var second = await ConnectAsync("MTR-0001", "demo-key-0001");
        await Task.Delay(500);

        Assert.True(await WaitUntilAsync(() => _composition.Sessions.IsConnected("MTR-0001")));
        Assert.Equal(1, _composition.Sessions.ConnectedCount);
    }


    private static async Task<bool> WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (condition())
            {
                return true;
            }

            await Task.Delay(20);
        }

        return condition();
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ServerConfiguration ConfigurationFor(int port)
    {
        var hasher = new ApiKeyHasher();

        MeterCredential Credential(string meterId, string key)
        {
            var salt = ApiKeyHasher.CreateSalt();
            return new MeterCredential
            {
                MeterId = meterId,
                Salt = salt,
                KeyHash = hasher.Hash(key, salt),
            };
        }

        return new ServerConfiguration
        {
            Server = new ServerOptions { BindAddress = "127.0.0.1", Port = port },
            Meters = new[]
            {
                Credential("MTR-0001", "demo-key-0001"),
                Credential("MTR-0002", "demo-key-0002"),
            },
        };
    }

    private async Task<IMqttClient> ConnectAsync(string meterId, string key)
    {
        var client = new MqttClientFactory().CreateMqttClient();
        await client.ConnectAsync(OptionsFor(meterId, key));
        return client;
    }

    /// <summary>Returns true when the broker refused the connection.</summary>
    private async Task<bool> TryConnectAsync(string meterId, string key)
    {
        using var client = new MqttClientFactory().CreateMqttClient();

        try
        {
            var result = await client.ConnectAsync(OptionsFor(meterId, key));
            return !string.Equals(result.ResultCode.ToString(), "Success", StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return true;
        }
    }

    private MqttClientOptions OptionsFor(string meterId, string key) => new MqttClientOptionsBuilder()
        .WithClientId(meterId)
        .WithTcpServer("127.0.0.1", _port)
        .WithCredentials(meterId, key)
        .WithTimeout(TimeSpan.FromSeconds(5))
        .Build();

    private sealed class RecordingHandler : IInboundHandler
    {
        private readonly Queue<(TopicContext Context, string Payload)> _messages = new();

        public MeterTopicKind Kind => MeterTopicKind.Reading;

        public IReadOnlyCollection<(TopicContext Context, string Payload)> Messages => _messages;

        public Task HandleAsync(TopicContext context, string payload, CancellationToken cancellationToken = default)
        {
            _messages.Enqueue((context, payload));
            return Task.CompletedTask;
        }

        public async Task<(TopicContext Context, string Payload)> NextMessage()
        {
            while (_messages.Count == 0)
            {
                await Task.Delay(25);
            }

            return _messages.Dequeue();
        }
    }

    private sealed class ErrorCollector
    {
        private readonly Queue<ErrorPayload> _errors = new();

        public Task SubscribeAsync(IMqttClient client, string meterId)
        {
            client.ApplicationMessageReceivedAsync += message =>
            {
                if (MeterJson.TryDeserialize<ErrorPayload>(message.ApplicationMessage.ConvertPayloadToString(), out var error)
                    && error is not null)
                {
                    _errors.Enqueue(error);
                }

                return Task.CompletedTask;
            };

            return client.SubscribeAsync(new MqttClientSubscribeOptionsBuilder()
                .WithTopicFilter(MeterTopics.GetStringForCheckingErrorsByMeterId(meterId), MqttQualityOfServiceLevel.AtLeastOnce)
                .Build());
        }

        public async Task<ErrorPayload> NextAsync()
        {
            while (_errors.Count == 0)
            {
                await Task.Delay(25);
            }

            return _errors.Dequeue();
        }
    }
}
