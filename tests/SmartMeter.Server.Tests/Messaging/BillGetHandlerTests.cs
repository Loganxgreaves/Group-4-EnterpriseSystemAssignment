using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using SmartMeter.Server.Domain;
using SmartMeter.Server.Messaging;
using SmartMeter.Server.Storage;
using Xunit;

namespace SmartMeter.Server.Tests.Messaging;

public class BillGetHandlerTests
{
    private const string MeterId = "MTR-0001";

    private readonly InMemoryRepositories _store = new();
    private readonly IMeterPublisher _publisher = Substitute.For<IMeterPublisher>();
    private readonly RecordingLogger<BillGetHandler> _logger = new();
    private readonly BillGetHandler _handler;

    public BillGetHandlerTests() =>
        _handler = new BillGetHandler(_store, _logger, _publisher);

    [Fact]
    public void AnswersBillRequests()
    {
        Assert.Equal(MeterTopicKind.BillRequest, _handler.Kind);
    }

    [Fact]
    public async Task PublishesTheStoredBill()
    {
        await _store.SaveAsync(OutcomeWithBill(StoredBill()));

        await _handler.HandleAsync(Context(), "{}", CancellationToken.None);

        await _publisher.Received(1).PublishBillAsync(
            MeterId,
            Arg.Is<BillPayload>(payload =>
                payload.MeterId == MeterId &&
                payload.AmountDue == 763.61m &&
                payload.Bands.Count == 1),
            Arg.Any<CancellationToken>());

        await _publisher.DidNotReceiveWithAnyArgs().PublishErrorAsync(
            Arg.Any<string>(), Arg.Any<ErrorPayload>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PublishesNothingWhenNoBillHasBeenProducedYet()
    {
        await _handler.HandleAsync(Context(), "{}", CancellationToken.None);

        await _publisher.DidNotReceiveWithAnyArgs().PublishBillAsync(
            Arg.Any<string>(), Arg.Any<BillPayload>(), Arg.Any<CancellationToken>());
        await _publisher.DidNotReceiveWithAnyArgs().PublishErrorAsync(
            Arg.Any<string>(), Arg.Any<ErrorPayload>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AnswersAnUnreadableRequestWithMalformedMessageAndPublishesNothingElse()
    {
        await _store.SaveAsync(OutcomeWithBill(StoredBill()));

        await _handler.HandleAsync(Context(), "{\"anything\":", CancellationToken.None);

        await _publisher.Received(1).PublishErrorAsync(
            MeterId,
            Arg.Is<ErrorPayload>(error => error.Code == ErrorCodes.MalformedMessage),
            Arg.Any<CancellationToken>());

        // the malformed branch must return: no bill and no second error
        await _publisher.DidNotReceiveWithAnyArgs().PublishBillAsync(
            Arg.Any<string>(), Arg.Any<BillPayload>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LogsTheMeterIdWhenARequestCannotBeRead()
    {
        await _handler.HandleAsync(Context(), "not json", CancellationToken.None);

        var messages = _logger.Messages;

        Assert.Contains(messages, message => message.Contains(MeterId, StringComparison.Ordinal));
    }

    private static TopicContext Context() => new()
    {
        MeterId = MeterId,
        Kind = MeterTopicKind.BillRequest,
        Topic = MeterTopics.GetStringForGettingBillByMeterId(MeterId),
    };

    private static ReadingOutcome OutcomeWithBill(Bill bill) => new()
    {
        MeterId = MeterId,
        Sequence = 2,
        Accepted = true,
        Bill = bill,
    };

    private static Bill StoredBill() => new()
    {
        MeterId = MeterId,
        TariffPlanId = "standard",
        OpeningRegisterKwh = 100.0m,
        ClosingRegisterKwh = 112.5m,
        PeriodKwh = 12.5m,
        EffectivePencePerKwh = 28.5m,
        EnergyPence = 356.25m,
        StandingChargePence = 371m,
        NetAmountPence = 727.25m,
        VatRate = 0.05m,
        VatPence = 36.36m,
        AmountDue = 763.61m,
        Currency = "GBP",
        Bands = new[]
        {
            new BillBand("Standard", "00:00-24:00", 28.5m, 12.5m, 356.25m),
        },
        PeriodStartUtc = new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero),
        GeneratedAtUtc = new DateTimeOffset(2026, 11, 17, 9, 0, 0, TimeSpan.Zero),
    };
}
