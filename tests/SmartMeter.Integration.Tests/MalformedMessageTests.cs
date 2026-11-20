using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using SmartMeter.Integration.Tests.Support;
using SmartMeter.Server.Messaging;
using Xunit;

namespace SmartMeter.Integration.Tests;

// Sends the server things a real meter never would, to check it copes instead of crashing.
public class MalformedMessageTests
{
    private const string MeterId = "MTR-0001";

    private static async Task<RawMqttClient> ConnectAsync(ServerHarness server)
    {
        RawMqttClient client = new RawMqttClient();
        bool accepted = await client.TryConnectAsync(server.Port, MeterId, TestMeters.KeyFor(MeterId));
        Assert.True(accepted);
        await client.ListenForErrorsAsync(MeterId);
        return client;
    }

    [Fact]
    public async Task UnknownTopicGetsAnUnknownTopicErrorBack()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        using RawMqttClient client = await ConnectAsync(server);

        await client.SendAsync("meters/" + MeterId + "/nonsense", "{}");

        ErrorPayload error = await client.WaitForErrorAsync();
        Assert.Equal(ErrorCodes.UnknownTopic, error.Code);
    }

    [Fact]
    public async Task TopicThatIsNotAMeterTopicGetsAnUnknownTopicErrorBack()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        using RawMqttClient client = await ConnectAsync(server);

        await client.SendAsync("hello/world", "{}");

        ErrorPayload error = await client.WaitForErrorAsync();
        Assert.Equal(ErrorCodes.UnknownTopic, error.Code);
    }

    [Fact]
    public async Task ReadingWithNoHandlerSetUpGetsAnInternalErrorBack()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        using RawMqttClient client = await ConnectAsync(server);

        await client.SendAsync(MeterTopics.GetStringForReadingByMeterId(MeterId), "{}");

        ErrorPayload error = await client.WaitForErrorAsync();
        Assert.Equal(ErrorCodes.Internal, error.Code);
    }

    [Fact]
    public async Task BrokenJsonIsPassedToTheHandlerWithoutCrashingTheServer()
    {
        RecordingHandler readings = new RecordingHandler(MeterTopicKind.Reading);
        await using ServerHarness server = await ServerHarness.StartAsync(new List<IInboundHandler> { readings });
        using RawMqttClient client = await ConnectAsync(server);

        await client.SendAsync(MeterTopics.GetStringForReadingByMeterId(MeterId), "{ this is not json");

        await readings.WaitForMessagesAsync(1);
        Assert.Equal("{ this is not json", readings.Messages[0].Payload);
        Assert.True(server.IsRunning);
        Assert.True(client.IsConnected);
    }

    [Fact]
    public async Task ServerKeepsWorkingAfterReceivingRubbish()
    {
        RecordingHandler readings = new RecordingHandler(MeterTopicKind.Reading);
        await using ServerHarness server = await ServerHarness.StartAsync(new List<IInboundHandler> { readings });
        using RawMqttClient client = await ConnectAsync(server);

        await client.SendAsync("hello/world", "rubbish");
        await client.SendAsync("meters/" + MeterId + "/nonsense", "more rubbish");
        await client.SendAsync(MeterTopics.GetStringForReadingByMeterId(MeterId), "{\"sequence\":1}");

        await readings.WaitForMessagesAsync(1);
        Assert.Equal("{\"sequence\":1}", readings.Messages[0].Payload);
    }
}
