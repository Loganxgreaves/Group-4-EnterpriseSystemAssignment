namespace SmartMeter.Client.Core.Configuration;


/// Contains the connection settings for one meter MQTT session.

public sealed record ClientOptions
{
    public string BrokerHost { get; init; } = "localhost";
    public int BrokerPort { get; init; } = 5061;
    public string MeterId { get; init; } = "MTR-0001";
    public string ApiKey { get; init; } = string.Empty;
    public TimeSpan ConnectionTimeout { get; init; } = TimeSpan.FromSeconds(10);
}
