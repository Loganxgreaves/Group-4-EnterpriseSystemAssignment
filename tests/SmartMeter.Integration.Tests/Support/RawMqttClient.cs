using MQTTnet;
using MQTTnet.Protocol;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Integration.Tests.Support;

// A plain MQTT connection with none of the meter's rules on top.
// Tests use it to send things the real meter never would, like broken JSON
// or messages on the wrong topic, and to collect the errors the server sends back.
public sealed class RawMqttClient : IDisposable
{
    private readonly IMqttClient _client;
    private readonly object _lock = new object();
    private readonly List<ErrorPayload> _errors = new List<ErrorPayload>();

    public RawMqttClient()
    {
        _client = new MqttClientFactory().CreateMqttClient();
        _client.ApplicationMessageReceivedAsync += OnMessageReceivedAsync;
    }

    public bool IsConnected
    {
        get { return _client.IsConnected; }
    }

    public List<ErrorPayload> Errors
    {
        get { lock (_lock) { return new List<ErrorPayload>(_errors); } }
    }

    // Returns true if the server let us in, false if it refused us.
    public async Task<bool> TryConnectAsync(int port, string meterId, string key)
    {
        MqttClientOptions options = new MqttClientOptionsBuilder()
            .WithClientId(meterId)
            .WithTcpServer("127.0.0.1", port)
            .WithCredentials(meterId, key)
            .WithTimeout(TimeSpan.FromSeconds(5))
            .Build();

        try
        {
            var result = await _client.ConnectAsync(options);
            return string.Equals(result.ResultCode.ToString(), "Success", StringComparison.Ordinal);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return false;
        }
    }

    // Sends any text at all on any topic.
    public Task SendAsync(string topic, string payload)
    {
        return _client.PublishStringAsync(topic, payload, MqttQualityOfServiceLevel.AtLeastOnce);
    }

    // Starts listening for the error messages the server sends to this meter.
    public Task ListenForErrorsAsync(string meterId)
    {
        string errorTopic = MeterTopics.GetStringForCheckingErrorsByMeterId(meterId);

        return _client.SubscribeAsync(new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter(errorTopic, MqttQualityOfServiceLevel.AtLeastOnce)
            .Build());
    }

    public async Task<ErrorPayload> WaitForErrorAsync()
    {
        await Wait.UntilAsync(() => Errors.Count > 0, "an error message from the server");
        return Errors[0];
    }

    private Task OnMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs message)
    {
        string text = message.ApplicationMessage.ConvertPayloadToString();

        if (MeterJson.TryDeserialize<ErrorPayload>(text, out ErrorPayload? error) && error != null)
        {
            lock (_lock)
            {
                _errors.Add(error);
            }
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _client.Dispose();
    }
}
