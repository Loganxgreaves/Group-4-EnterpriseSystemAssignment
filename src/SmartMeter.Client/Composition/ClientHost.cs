using SmartMeter.Client.Core.Configuration;
using SmartMeter.Client.Core.Runtime;
using SmartMeter.Client.Core.Transport;

namespace SmartMeter.Client.Composition;

/// <summary>
/// Builds and owns one MQTT connection and runner session for every configured meter.
/// </summary>
public sealed class ClientHost : IAsyncDisposable
{
    private readonly List<MeterMqttConnection> _connections;

    private ClientHost(IReadOnlyList<IMeterRunner> runners, List<MeterMqttConnection> connections)
    {
        Runners = runners;
        _connections = connections;
    }

    public IReadOnlyList<IMeterRunner> Runners { get; }

    public static ClientHost Create(CommandLineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var connections = new List<MeterMqttConnection>(options.MeterCount);
        var runners = new List<IMeterRunner>(options.MeterCount);

        try
        {
            for (var meterNumber = 1; meterNumber <= options.MeterCount; meterNumber++)
            {
                var meterId = $"MTR-{meterNumber:0000}";
                var clientOptions = new ClientOptions
                {
                    MeterId = meterId,
                    BrokerHost = options.BrokerHost,
                    BrokerPort = options.BrokerPort,
                    ApiKey = options.GetApiKeyForMeter(meterId)
                };
                var connection = new MeterMqttConnection(clientOptions);
                connections.Add(connection);
                runners.Add(MeterRunnerFactory.Create(meterId, connection));
            }

            return new ClientHost(runners, connections);
        }
        catch
        {
            foreach (var connection in connections)
            {
                connection.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }

            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var connection in _connections)
        {
            await connection.DisposeAsync();
        }
    }
}
