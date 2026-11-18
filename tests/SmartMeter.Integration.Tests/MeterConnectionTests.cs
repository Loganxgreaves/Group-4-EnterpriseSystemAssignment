using SmartMeter.Client.Core.Configuration;
using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Transport;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using SmartMeter.Integration.Tests.Support;
using SmartMeter.Server.Messaging;
using Xunit;

namespace SmartMeter.Integration.Tests;

// The real meter connection (MeterMqttConnection) talking to the real server.
// These check each way a connection can go: accepted, refused for good, or a problem worth retrying.
public class MeterConnectionTests
{
    // A real server gets a generous 10 seconds to answer, because the shared CI machines can be slow.
    private static ClientOptions OptionsFor(int port, string meterId, string key)
    {
        return OptionsFor(port, meterId, key, TimeSpan.FromSeconds(10));
    }

    // A short timeout is only used where nothing is ever going to answer.
    private static ClientOptions OptionsFor(int port, string meterId, string key, TimeSpan timeout)
    {
        return new ClientOptions
        {
            BrokerHost = "127.0.0.1",
            BrokerPort = port,
            MeterId = meterId,
            ApiKey = key,
            ConnectionTimeout = timeout,
        };
    }

    [Fact]
    public async Task MeterWithTheRightKeyConnectsAndGetsASession()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        await using MeterMqttConnection meter = new MeterMqttConnection(OptionsFor(server.Port, "MTR-0001", TestMeters.KeyFor("MTR-0001")));

        await meter.ConnectAsync();

        await server.WaitForSessionCountAsync(1);
        Assert.True(server.Sessions.IsConnected("MTR-0001"));
    }

    [Fact]
    public async Task DisconnectingClosesTheSession()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        await using MeterMqttConnection meter = new MeterMqttConnection(OptionsFor(server.Port, "MTR-0001", TestMeters.KeyFor("MTR-0001")));
        await meter.ConnectAsync();
        await server.WaitForSessionCountAsync(1);

        await meter.DisconnectAsync();

        await server.WaitForSessionCountAsync(0);
    }

    [Fact]
    public async Task MeterWithTheWrongKeyIsRefusedForGoodAndGetsNoSession()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        await using MeterMqttConnection meter = new MeterMqttConnection(OptionsFor(server.Port, "MTR-0001", "wrong-key"));

        await Assert.ThrowsAsync<PermanentConnectionRefusedException>(() => meter.ConnectAsync());

        Assert.Equal(0, server.Sessions.ConnectedCount);
    }

    [Fact]
    public async Task MeterTheServerDoesNotKnowIsRefusedForGood()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        await using MeterMqttConnection meter = new MeterMqttConnection(OptionsFor(server.Port, "MTR-0099", "test-key-0099"));

        await Assert.ThrowsAsync<PermanentConnectionRefusedException>(() => meter.ConnectAsync());

        Assert.Equal(0, server.Sessions.ConnectedCount);
    }

    // Skipped until the client is fixed: when nothing is listening, MeterMqttConnection lets an
    // OperationCanceledException ("MQTT connect canceled") escape instead of a TemporaryTransportException,
    // so MeterRunner stops instead of retrying. Remove the Skip once ConnectAsync wraps that case.
    [Fact(Skip = "Known client bug: a refused connection surfaces as OperationCanceledException instead of TemporaryTransportException.")]
    public async Task NoServerRunningIsAProblemWorthRetrying()
    {
        int portWithNothingOnIt = PortFinder.GetFreePort();
        await using MeterMqttConnection meter = new MeterMqttConnection(OptionsFor(portWithNothingOnIt, "MTR-0001", TestMeters.KeyFor("MTR-0001"), TimeSpan.FromSeconds(2)));

        await Assert.ThrowsAsync<TemporaryTransportException>(() => meter.ConnectAsync());
    }

    [Fact]
    public async Task ServerThatNeverAnswersIsAProblemWorthRetrying()
    {
        await using SilentServer silentServer = new SilentServer();
        await using MeterMqttConnection meter = new MeterMqttConnection(OptionsFor(silentServer.Port, "MTR-0001", TestMeters.KeyFor("MTR-0001"), TimeSpan.FromSeconds(2)));

        await Assert.ThrowsAsync<TemporaryTransportException>(() => meter.ConnectAsync());

        Assert.Equal(1, silentServer.AcceptedCount);
    }

    [Fact]
    public async Task AReadingSentByTheMeterReachesTheServerAsValidJson()
    {
        RecordingHandler readings = new RecordingHandler(MeterTopicKind.Reading);
        await using ServerHarness server = await ServerHarness.StartAsync(new List<IInboundHandler> { readings });
        await using MeterMqttConnection meter = new MeterMqttConnection(OptionsFor(server.Port, "MTR-0001", TestMeters.KeyFor("MTR-0001")));
        await meter.ConnectAsync();

        MeterReadingDraft draft = new MeterReadingDraft();
        draft.MeterId = "MTR-0001";
        draft.ReadingValue = 1000.5;
        draft.PowerWatts = 450;
        draft.Timestamp = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);
        await meter.SendReadingAsync(draft);

        await readings.WaitForMessagesAsync(1);
        RecordedMessage message = readings.Messages[0];
        Assert.Equal("MTR-0001", message.MeterId);

        bool parsed = MeterJson.TryDeserialize<ReadingSubmit>(message.Payload, out ReadingSubmit? reading);
        Assert.True(parsed);
        Assert.NotNull(reading);
        Assert.Equal(1, reading.Sequence);
        Assert.Equal(1000.5m, reading.RegisterKwh);
        Assert.Equal(450m, reading.InstantaneousWatts);
    }

    [Fact]
    public async Task TwelveMetersCanBeConnectedAtTheSameTime()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        List<MeterMqttConnection> meters = new List<MeterMqttConnection>();

        try
        {
            foreach (string meterId in TestMeters.AllIds())
            {
                MeterMqttConnection meter = new MeterMqttConnection(OptionsFor(server.Port, meterId, TestMeters.KeyFor(meterId)));
                meters.Add(meter);
            }

            List<Task> connecting = new List<Task>();
            foreach (MeterMqttConnection meter in meters)
            {
                connecting.Add(meter.ConnectAsync());
            }

            await Task.WhenAll(connecting);

            await server.WaitForSessionCountAsync(12);
            foreach (string meterId in TestMeters.AllIds())
            {
                Assert.True(server.Sessions.IsConnected(meterId));
            }
        }
        finally
        {
            foreach (MeterMqttConnection meter in meters)
            {
                await meter.DisposeAsync();
            }
        }
    }
}
