using System.Buffers;
using Microsoft.Extensions.Configuration;
using MQTTnet;
using MQTTnet.Protocol;



// Grabs the config from appsettings.json which is shared between Pub and Sub
var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)   
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

//Gets the broker section from the appsettings.json
var broker = configuration.GetSection("Broker").Get<BrokerOptions>()
             ?? throw new InvalidOperationException("No 'Broker' section in appsettings.json");

//Creates a factory and a client which a publicer is
var factory = new MqttClientFactory();          
var client  = factory.CreateMqttClient();

client.ApplicationMessageReceivedAsync += args =>
{
    var topic = args.ApplicationMessage.Topic;
    var payload = System.Text.Encoding.UTF8.GetString(
        args.ApplicationMessage.Payload.ToArray());   
    Console.WriteLine($"{topic}  {payload}");
    return Task.CompletedTask;
};

var builder = new MqttClientOptionsBuilder()
    .WithTcpServer(broker.Host, broker.Port)
    .WithClientId($"echo-{Guid.NewGuid():N}"[..20])
    .WithCleanSession();

if (!string.IsNullOrWhiteSpace(broker.Username))
    builder = builder.WithCredentials(broker.Username, broker.Password ?? string.Empty);

//Builds the MqttClient options by providing a TCP server and a GUID to identify the client 
var options = builder.Build();

//Tries to connect the client 
var result = await client.ConnectAsync(options);

//Checks if the connection was sucessful
if (result.ResultCode is not MqttClientConnectResultCode.Success)
{
    Console.WriteLine($"Refused: {result.ResultCode}");
    return 1;
}

var subscribeOptions = factory.CreateSubscribeOptionsBuilder()
    .WithTopicFilter(broker.Topic, MqttQualityOfServiceLevel.AtLeastOnce)
    .Build();

var subResult = await client.SubscribeAsync(subscribeOptions);
foreach (var item in subResult.Items)
    Console.WriteLine($"subscribed {item.TopicFilter.Topic} -> {item.ResultCode}");


using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

try { await Task.Delay(Timeout.Infinite, cts.Token); }
catch (OperationCanceledException) { }

await client.DisconnectAsync();
client.Dispose();

return 0;
//Broker options so that we can deserialise the appsettings into types
internal sealed record BrokerOptions
{
    public string Host { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 1883;
    public string Topic { get; init; } = "";
    public string? Username { get; init; }
    public string? Password { get; init; }
}