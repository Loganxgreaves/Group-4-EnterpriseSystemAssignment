using System.Net;
using System.Net.Sockets;
using SmartMeter.Client.Core.Configuration;
using SmartMeter.Client.Core.Transport;
using Xunit;

namespace SmartMeter.Client.Core.Tests.Transport;

public class MeterMqttConnectionTests
{
    [Fact]
    public async Task UnavailableBrokerIsReportedAsTemporaryTransportFailure()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        await using var connection = new MeterMqttConnection(new ClientOptions
        {
            BrokerHost = IPAddress.Loopback.ToString(),
            BrokerPort = port,
            MeterId = "MTR-0001",
            ConnectionTimeout = TimeSpan.FromSeconds(2)
        });

        await Assert.ThrowsAsync<TemporaryTransportException>(
            () => connection.ConnectAsync());
    }

    [Fact]
    public async Task CallerCancellationIsNotConvertedToTransportFailure()
    {
        await using var connection = new MeterMqttConnection(new ClientOptions
        {
            BrokerHost = IPAddress.Loopback.ToString(),
            BrokerPort = 5061,
            MeterId = "MTR-0001"
        });
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => connection.ConnectAsync(cancellation.Token));
    }
}
