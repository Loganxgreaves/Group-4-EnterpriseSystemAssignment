using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Protocol;
using MQTTnet.Server;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Server.Messaging;

/// <summary>
/// Publishes server-owned messages to meters through the embedded broker.
/// </summary>
/// <remarks>
/// Bills are published with the retain flag so a meter that reconnects or asks with <c>bill/get</c>
/// receives its latest bill instead of waiting for the next reading to be priced.
/// </remarks>
public sealed class MqttMessagePublisher : IMeterPublisher
{
    private readonly MqttServer _server;
    private readonly ILogger<MqttMessagePublisher> _logger;

    public MqttMessagePublisher(MqttServer server, ILogger<MqttMessagePublisher> logger)
    {
        _server = server ?? throw new ArgumentNullException(nameof(server));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task PublishBillAsync(string meterId, BillPayload bill, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bill);

        return PublishAsync(
            MeterTopics.GetStringForBillingByMeterId(meterId),
            bill,
            retain: true,
            cancellationToken);
    }

    public Task PublishErrorAsync(string meterId, ErrorPayload error, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(error);

        return PublishAsync(
            MeterTopics.GetStringForCheckingErrorsByMeterId(meterId),
            error,
            retain: false,
            cancellationToken);
    }

    public Task PublishGridAlertAsync(GridAlertPayload alert, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(alert);

        return PublishAsync(MeterTopics.GridAlert, alert, retain: false, cancellationToken);
    }

    private async Task PublishAsync<T>(
        string topic,
        T payload,
        bool retain,
        CancellationToken cancellationToken)
    {
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(MeterJson.Serialize(payload))
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .WithRetainFlag(retain)
            .Build();

        _logger.LogDebug("Publishing {PayloadType} on {Topic} (retain: {Retain}).", typeof(T).Name, topic, retain);

        await _server.InjectApplicationMessage(new InjectedMqttApplicationMessage(message), cancellationToken);
    }
}
