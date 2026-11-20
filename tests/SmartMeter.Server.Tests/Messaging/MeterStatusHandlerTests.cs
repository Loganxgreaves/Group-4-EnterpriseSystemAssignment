using SmartMeter.Contracts;
using SmartMeter.Server.Messaging;
using Xunit;

namespace SmartMeter.Server.Tests.Messaging;

public class MeterStatusHandlerTests
{
    private const string MeterId = "MTR-0001";

    private readonly RecordingLogger<MeterStatusHandler> _logger = new();
    private readonly MeterStatusHandler _handler;

    public MeterStatusHandlerTests() => _handler = new MeterStatusHandler(_logger);

    [Fact]
    public void AnswersStatusMessages()
    {
        Assert.Equal(MeterTopicKind.Status, _handler.Kind);
    }

    [Fact]
    public async Task LogsTheMeterIdAndThePayload()
    {
        await _handler.HandleAsync(Context(), "{\"firmware\":\"1.2.3\"}", CancellationToken.None);

        Assert.Contains(
            _logger.Messages,
            message => message.Contains(MeterId, StringComparison.Ordinal)
                && message.Contains("1.2.3", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AcceptsAPayloadItCannotUnderstand()
    {
        // no DTO is frozen for the status topic, so the handler logs and never parses
        await _handler.HandleAsync(Context(), "not json at all", CancellationToken.None);
        await _handler.HandleAsync(Context(), string.Empty, CancellationToken.None);

        Assert.Equal(2, _logger.Messages.Count);
    }

    private static TopicContext Context() => new()
    {
        MeterId = MeterId,
        Kind = MeterTopicKind.Status,
        Topic = MeterTopics.GetStringForCheckingStatusOfMeterByMeterId(MeterId),
    };
}
