using Microsoft.Extensions.Logging.Abstractions;
using SmartMeter.Client.Core.Configuration;
using SmartMeter.Client.Core.Transport;
using SmartMeter.Contracts.Messages;
using SmartMeter.Integration.Tests.Support;
using SmartMeter.Server.Alerts;
using SmartMeter.Server.Configuration;
using Xunit;

namespace SmartMeter.Integration.Tests;

// Twelve real meters against the real server, checking the two things the brief cares about
// when lots of meters are connected at once.
public class AlertAndChurnTests
{
    private static List<MeterMqttConnection> CreateTwelveMeters(ServerHarness server)
    {
        List<MeterMqttConnection> meters = new List<MeterMqttConnection>();

        foreach (string meterId in TestMeters.AllIds())
        {
            ClientOptions options = new ClientOptions
            {
                BrokerHost = "127.0.0.1",
                BrokerPort = server.Port,
                MeterId = meterId,
                ApiKey = TestMeters.KeyFor(meterId),
                ConnectionTimeout = TimeSpan.FromSeconds(10),
            };
            meters.Add(new MeterMqttConnection(options));
        }

        return meters;
    }

    private static async Task ConnectAllAsync(List<MeterMqttConnection> meters)
    {
        List<Task> connecting = new List<Task>();
        foreach (MeterMqttConnection meter in meters)
        {
            connecting.Add(meter.ConnectAsync());
        }

        await Task.WhenAll(connecting);
    }

    private static async Task DisconnectAndDisposeAllAsync(List<MeterMqttConnection> meters)
    {
        List<Task> disconnecting = new List<Task>();
        foreach (MeterMqttConnection meter in meters)
        {
            disconnecting.Add(meter.DisconnectAsync());
        }

        await Task.WhenAll(disconnecting);

        foreach (MeterMqttConnection meter in meters)
        {
            await meter.DisposeAsync();
        }
    }

    // Covers: "Push alerts to clients if there is a problem with the electricity grid".
    [Fact]
    public async Task AGridAlertReachesAllTwelveMetersExactlyOnce()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        List<MeterMqttConnection> meters = CreateTwelveMeters(server);

        // Count the alerts each meter gets.
        object countsLock = new object();
        Dictionary<int, List<string>> alertsPerMeter = new Dictionary<int, List<string>>();
        for (int i = 0; i < meters.Count; i++)
        {
            int meterNumber = i;
            alertsPerMeter[meterNumber] = new List<string>();
            meters[i].GridAlertReceived += alert =>
            {
                lock (countsLock)
                {
                    alertsPerMeter[meterNumber].Add(alert.AlertId);
                }
            };
        }

        try
        {
            await ConnectAllAsync(meters);
            await server.WaitForSessionCountAsync(12);

            // Send one alert using the server's real alert publisher.
            AlertOptions alertOptions = new AlertOptions { Enabled = false, IntervalSeconds = 60 };
            GridAlertPublisher alerts = new GridAlertPublisher(server.Publisher, alertOptions, NullLogger<GridAlertPublisher>.Instance);
            GridAlertPayload sent = await alerts.PublishAsync(CancellationToken.None);

            await Wait.UntilAsync(() =>
            {
                lock (countsLock)
                {
                    foreach (List<string> received in alertsPerMeter.Values)
                    {
                        if (received.Count == 0)
                        {
                            return false;
                        }
                    }

                    return true;
                }
            }, "every meter to get the alert");

            // Give any duplicates a moment to turn up, then check each meter got it exactly once.
            await Task.Delay(500);
            lock (countsLock)
            {
                foreach (List<string> received in alertsPerMeter.Values)
                {
                    string only = Assert.Single(received);
                    Assert.Equal(sent.AlertId, only);
                }
            }
        }
        finally
        {
            await DisconnectAndDisposeAllAsync(meters);
        }
    }

    // Covers: "Support multiple concurrent clients" and "at least twelve clients connected concurrently".
    [Fact]
    public async Task TwelveMetersCanConnectAndDisconnectRepeatedlyWithNoSessionsLeftOver()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();

        for (int round = 1; round <= 3; round++)
        {
            List<MeterMqttConnection> meters = CreateTwelveMeters(server);

            await ConnectAllAsync(meters);
            await server.WaitForSessionCountAsync(12);

            await DisconnectAndDisposeAllAsync(meters);
            await server.WaitForSessionCountAsync(0);
        }

        Assert.Equal(0, server.Sessions.ConnectedCount);
    }
}
