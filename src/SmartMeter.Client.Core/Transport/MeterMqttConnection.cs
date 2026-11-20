using System.Net.Sockets;
using System.Text;
using System.Buffers;
using MQTTnet;
using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using Microsoft.Extensions.Logging;
using SmartMeter.Client.Core.Configuration;
using SmartMeter.Client.Core.Generation;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.Transport;


/// Provides the MQTT transport for one meter, including authentication, subscriptions,
/// JSON publishing, server bill reception, and transport-error translation.
public sealed class MeterMqttConnection : IMeterConnection, IAsyncDisposable
{
    private readonly ClientOptions _options;
    private readonly IMqttClient _client;
    private long _sequence;

    public MeterMqttConnection(ClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.BrokerHost);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.MeterId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.BrokerPort);
        if (options.ConnectionTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Connection timeout must be positive.");
        }

        _options = options;
        _ = MeterTopics.GetStringForReadingByMeterId(options.MeterId);
        _client = new MqttClientFactory().CreateMqttClient();
        _client.ApplicationMessageReceivedAsync += OnApplicationMessageReceivedAsync;
    }

    public event Action<BillPayload>? BillReceived;

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        // Connection section: configure MQTT 5, authenticate, subscribe, and resynchronise the latest bill.
        var mqttOptionsBuilder = new MqttClientOptionsBuilder()
            .WithClientId(_options.MeterId)
            .WithTcpServer(_options.BrokerHost, _options.BrokerPort)
            .WithProtocolVersion(MqttProtocolVersion.V500)
            .WithTimeout(_options.ConnectionTimeout);

        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            mqttOptionsBuilder.WithCredentials(_options.MeterId, _options.ApiKey);
        }

        try
        {
            var result = await _client.ConnectAsync(mqttOptionsBuilder.Build(), cancellationToken);
            if (!string.Equals(result.ResultCode.ToString(), "Success", StringComparison.Ordinal))
            {
                var resultCode = result.ResultCode.ToString();
                if (resultCode is "NotAuthorized" or
                    "BadUserNameOrPassword" or
                    "ClientIdentifierNotValid" or
                    "Banned")
                {
                    throw new PermanentConnectionRefusedException(
                        $"The broker permanently refused meter '{_options.MeterId}' with result '{resultCode}'.");
                }

                throw new TemporaryTransportException(
                    $"The broker could not accept meter '{_options.MeterId}' right now: {resultCode}.",
                    new InvalidOperationException(result.ReasonString ?? resultCode));
            }

            var billTopic = MeterTopics.GetStringForBillingByMeterId(_options.MeterId);
            await _client.SubscribeAsync(
                new MqttClientSubscribeOptionsBuilder()
                    .WithTopicFilter(billTopic, MqttQualityOfServiceLevel.AtLeastOnce)
                    .Build(),
                cancellationToken);
            await _client.SubscribeAsync(
                new MqttClientSubscribeOptionsBuilder()
                    .WithTopicFilter(MeterTopics.GridAlert, MqttQualityOfServiceLevel.AtLeastOnce)
                    .Build(),
                cancellationToken);

            var billRequest = new BillGet();
            await PublishJsonAsync(
                MeterTopics.GetStringForGettingBillByMeterId(_options.MeterId),
                billRequest,
                cancellationToken);
        }
        catch (PermanentConnectionRefusedException)
        {
            await DisconnectAfterFailedSetupAsync();
            throw;
        }
        catch (TemporaryTransportException)
        {
            await DisconnectAfterFailedSetupAsync();
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await DisconnectAfterFailedSetupAsync();
            throw;
        }
        catch (OperationCanceledException exception)
        {
            await DisconnectAfterFailedSetupAsync();
            throw new TemporaryTransportException(
                $"Connection to broker '{_options.BrokerHost}:{_options.BrokerPort}' was interrupted.",
                exception);
        }
        catch (MqttCommunicationException exception)
        {
            await DisconnectAfterFailedSetupAsync();
            throw new TemporaryTransportException(
                $"Communication with broker '{_options.BrokerHost}:{_options.BrokerPort}' failed.",
                exception);
        }
        catch (TimeoutException exception)
        {
            await DisconnectAfterFailedSetupAsync();
            throw new TemporaryTransportException(
                $"Connection to broker '{_options.BrokerHost}:{_options.BrokerPort}' timed out.",
                exception);
        }
        catch (SocketException exception)
        {
            await DisconnectAfterFailedSetupAsync();
            throw new TemporaryTransportException(
                $"Could not reach broker '{_options.BrokerHost}:{_options.BrokerPort}'.",
                exception);
        }
        catch (IOException exception)
        {
            await DisconnectAfterFailedSetupAsync();
            throw new TemporaryTransportException(
                $"Communication with broker '{_options.BrokerHost}:{_options.BrokerPort}' failed.",
                exception);
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        if (_client.IsConnected)
        {
            await _client.DisconnectAsync(cancellationToken: cancellationToken);
        }
    }

    public async Task SendReadingAsync(
        MeterReadingDraft reading,
        CancellationToken cancellationToken = default)
    {
        // Publishing section: convert one generated reading into its versioned MQTT JSON message.
        ArgumentNullException.ThrowIfNull(reading);
        if (!string.Equals(reading.MeterId, _options.MeterId, StringComparison.Ordinal))
        {
            throw new ArgumentException("Reading meter ID does not match this connection.", nameof(reading));
        }

        var message = new ReadingSubmit
        {
            Sequence = Interlocked.Increment(ref _sequence),
            RegisterKwh = checked((decimal)reading.ReadingValue),
            InstantaneousWatts = reading.PowerWatts,
            ReadAtUtc = new DateTimeOffset(DateTime.SpecifyKind(reading.Timestamp, DateTimeKind.Utc))
        };

        try
        {
            await PublishJsonAsync(
                MeterTopics.GetStringForReadingByMeterId(_options.MeterId),
                message,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            throw new TemporaryTransportException("Publishing the meter reading was interrupted.", exception);
        }
        catch (MqttCommunicationException exception)
        {
            throw new TemporaryTransportException("Publishing the meter reading failed.", exception);
        }
        catch (TimeoutException exception)
        {
            throw new TemporaryTransportException("Publishing the meter reading timed out.", exception);
        }
        catch (SocketException exception)
        {
            throw new TemporaryTransportException("The broker connection was interrupted while publishing.", exception);
        }
        catch (IOException exception)
        {
            throw new TemporaryTransportException("Publishing the meter reading failed.", exception);
        }
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task PublishJsonAsync<T>(
        string topic,
        T message,
        CancellationToken cancellationToken)
    {
        var mqttMessage = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(MeterJson.Serialize(message))
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();

        await _client.PublishAsync(mqttMessage, cancellationToken);
    }

    private async Task DisconnectAfterFailedSetupAsync()
    {
        if (_client.IsConnected)
        {
            await _client.DisconnectAsync();
        }
    }

    private Task OnApplicationMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs eventArgs)
    {
        // Incoming-message section: route grid alerts and this meter's bill payload to their view-model events.
        if (string.Equals(eventArgs.ApplicationMessage.Topic, MeterTopics.GridAlert, StringComparison.Ordinal))
        {
            var alertJson = Encoding.UTF8.GetString(eventArgs.ApplicationMessage.Payload.ToArray());
            if (MeterJson.TryDeserialize<GridAlertPayload>(alertJson, out var alert) &&
                alert is not null)
            {
                GridAlertReceived?.Invoke(alert);
            }
            else
            {
                Console.Error.WriteLine("Ignored invalid grid alert message.");
            }

            return Task.CompletedTask;
        }

        if (!string.Equals(
                eventArgs.ApplicationMessage.Topic,
                MeterTopics.GetStringForBillingByMeterId(_options.MeterId),
                StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        var json = Encoding.UTF8.GetString(eventArgs.ApplicationMessage.Payload.ToArray());
        if (MeterJson.TryDeserialize<BillPayload>(json, out var bill) &&
            bill is not null &&
            string.Equals(bill.MeterId, _options.MeterId, StringComparison.Ordinal))
        {
            BillReceived?.Invoke(bill);
        }
        else
        {
            Console.Error.WriteLine($"Ignored invalid bill message for meter '{_options.MeterId}'.");
        }

        return Task.CompletedTask;
    }

    public event Action<GridAlertPayload>? GridAlertReceived;
}
