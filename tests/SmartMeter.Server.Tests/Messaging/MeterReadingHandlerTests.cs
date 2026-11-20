using NSubstitute;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using SmartMeter.Server.Domain;
using SmartMeter.Server.Messaging;
using SmartMeter.Server.Storage;
using Xunit;

namespace SmartMeter.Server.Tests.Messaging;

public class MeterReadingHandlerTests
{
    private const string MeterId = "MTR-0001";
    private static readonly DateTimeOffset Start = new(2026, 11, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 11, 17, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryRepositories _store = new();
    private readonly IMeterPublisher _publisher = Substitute.For<IMeterPublisher>();
    private readonly IBillingService _billing = Substitute.For<IBillingService>();
    private readonly RecordingLogger<MeterReadingHandler> _logger = new();
    private readonly MeterReadingHandler _handler;

    public MeterReadingHandlerTests() =>
        _handler = new MeterReadingHandler(
            _publisher,
            _billing,
            _store,      // one store behind all three repository interfaces
            _store,
            _store,
            _logger);

    [Fact]
    public async Task PublishesABillWhenThereIsAPreviousReading()
    {
        await SeedMeterAsync();
        await SeedReadingAsync(1, 100m, Start);
        _billing.CreateBill(Arg.Any<Meter>(), Arg.Any<MeterReading>(), Arg.Any<MeterReading>())
            .Returns(BillFrom(100m, 112.5m));

        await _handler.HandleAsync(Context(), ReadingJson(2, 112.5m, End), CancellationToken.None);

        await _publisher.Received(1).PublishBillAsync(
            MeterId,
            Arg.Is<BillPayload>(payload =>
                payload.MeterId == MeterId &&
                payload.ClosingRegisterKwh == 112.5m &&
                payload.AmountDue == 763.61m),
            Arg.Any<CancellationToken>());

        await _publisher.DidNotReceiveWithAnyArgs().PublishErrorAsync(
            Arg.Any<string>(), Arg.Any<ErrorPayload>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StoresTheReadingAndAnAcceptedOutcome()
    {
        await SeedMeterAsync();
        await SeedReadingAsync(1, 100m, Start);
        _billing.CreateBill(Arg.Any<Meter>(), Arg.Any<MeterReading>(), Arg.Any<MeterReading>())
            .Returns(BillFrom(100m, 112.5m));

        await _handler.HandleAsync(Context(), ReadingJson(2, 112.5m, End), CancellationToken.None);

        var readings = await _store.GetByMeterAsync(MeterId);
        Assert.Equal(2, readings.Count);
        Assert.Equal(2, readings[^1].Sequence);
        Assert.Equal(112.5m, readings[^1].RegisterKwh);

        var outcome = await _store.GetLatestOutcomeAsync(MeterId);
        Assert.NotNull(outcome);
        Assert.True(outcome!.Accepted);
        Assert.NotNull(outcome.Bill);
        Assert.Equal(763.61m, outcome.Bill!.AmountDue);
    }

    [Fact]
    public async Task StoresTheFirstReadingWithoutBillingIt()
    {
        await SeedMeterAsync();

        await _handler.HandleAsync(Context(), ReadingJson(1, 100m, Start), CancellationToken.None);

        _billing.DidNotReceiveWithAnyArgs().CreateBill(
            Arg.Any<Meter>(), Arg.Any<MeterReading>(), Arg.Any<MeterReading>());
        await _publisher.DidNotReceiveWithAnyArgs().PublishBillAsync(
            Arg.Any<string>(), Arg.Any<BillPayload>(), Arg.Any<CancellationToken>());
        await _publisher.DidNotReceiveWithAnyArgs().PublishErrorAsync(
            Arg.Any<string>(), Arg.Any<ErrorPayload>(), Arg.Any<CancellationToken>());

        var readings = await _store.GetByMeterAsync(MeterId);
        Assert.Single(readings);

        var outcome = await _store.GetLatestOutcomeAsync(MeterId);
        Assert.NotNull(outcome);
        Assert.True(outcome!.Accepted);
        Assert.Null(outcome.Bill);
    }

    [Fact]
    public async Task AnswersAMalformedPayloadWithMalformedMessage()
    {
        await SeedMeterAsync();

        await _handler.HandleAsync(Context(), "{\"sequence\":", CancellationToken.None);

        await _publisher.Received(1).PublishErrorAsync(
            MeterId,
            Arg.Is<ErrorPayload>(error => error.Code == ErrorCodes.MalformedMessage),
            Arg.Any<CancellationToken>());

        await _publisher.DidNotReceiveWithAnyArgs().PublishBillAsync(
            Arg.Any<string>(), Arg.Any<BillPayload>(), Arg.Any<CancellationToken>());
        Assert.Empty(await _store.GetByMeterAsync(MeterId));
    }

    [Fact]
    public async Task LogsTheMeterIdWhenAPayloadCannotBeRead()
    {
        await SeedMeterAsync();

        await _handler.HandleAsync(Context(), "not json", CancellationToken.None);

        Assert.Contains(
            _logger.Messages,
            message => message.Contains(MeterId, StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnswersAnUnregisteredMeterWithNotAuthorised()
    {
        await _handler.HandleAsync(Context(), ReadingJson(1, 100m, End), CancellationToken.None);

        await _publisher.Received(1).PublishErrorAsync(
            MeterId,
            Arg.Is<ErrorPayload>(error => error.Code == ErrorCodes.NotAuthorized),
            Arg.Any<CancellationToken>());

        Assert.Empty(await _store.GetByMeterAsync(MeterId));
    }

    [Fact]
    public async Task ARepeatedReadingIsNotBilledTwice()
    {
        await SeedMeterAsync();
        await SeedReadingAsync(1, 100m, Start);
        _billing.CreateBill(Arg.Any<Meter>(), Arg.Any<MeterReading>(), Arg.Any<MeterReading>())
            .Returns(BillFrom(100m, 112.5m));

        await _handler.HandleAsync(Context(), ReadingJson(2, 112.5m, End), CancellationToken.None);
        // the meter retries the same reading after a lost acknowledgement
        await _handler.HandleAsync(Context(), ReadingJson(2, 112.5m, End), CancellationToken.None);

        _billing.Received(1).CreateBill(
            Arg.Any<Meter>(), Arg.Any<MeterReading>(), Arg.Any<MeterReading>());

        var readings = await _store.GetByMeterAsync(MeterId);
        Assert.Equal(2, readings.Count);
    }

    [Theory]
    [InlineData(9, 101)]
    [InlineData(10, 101)]
    [InlineData(11, 99)]
    public async Task RejectsStaleReadingBeforeStorageAndBilling(long sequence, int register)
    {
        await SeedMeterAsync();
        await SeedReadingAsync(10, 100m, Start);

        await _handler.HandleAsync(Context(), ReadingJson(sequence, register, End), CancellationToken.None);

        Assert.Single(await _store.GetByMeterAsync(MeterId));
        var outcome = await _store.GetLatestOutcomeAsync(MeterId);
        Assert.NotNull(outcome);
        Assert.False(outcome.Accepted);
        Assert.Equal(ErrorCodes.StaleRegister, outcome.ErrorCode);
        _billing.DidNotReceiveWithAnyArgs().CreateBill(default!, default!, default!);
        await _publisher.Received(1).PublishErrorAsync(MeterId,
            Arg.Is<ErrorPayload>(error => error.Code == ErrorCodes.StaleRegister), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AcceptsAnUnchangedRegisterWhenTheSequenceAdvances()
    {
        await SeedMeterAsync();
        await SeedReadingAsync(10, 100m, Start);
        _billing.CreateBill(Arg.Any<Meter>(), Arg.Any<MeterReading>(), Arg.Any<MeterReading>())
            .Returns(BillFrom(100m, 100m));

        await _handler.HandleAsync(Context(), ReadingJson(11, 100m, End), CancellationToken.None);

        Assert.True((await _store.GetLatestOutcomeAsync(MeterId))!.Accepted);
        Assert.Equal(11L, (await _store.GetLatestAsync(MeterId))!.Sequence);
    }

    private static TopicContext Context() => new()
    {
        MeterId = MeterId,
        Kind = MeterTopicKind.Reading,
        Topic = MeterTopics.GetStringForReadingByMeterId(MeterId),
    };

    private static string ReadingJson(long sequence, decimal registerKwh, DateTimeOffset readAt) =>
        MeterJson.Serialize(new ReadingSubmit
        {
            Sequence = sequence,
            RegisterKwh = registerKwh,
            InstantaneousWatts = 450m,
            ReadAtUtc = readAt,
        });

    private Task SeedMeterAsync() => _store.SaveAsync(new Meter(MeterId, "standard"));

    private Task SeedReadingAsync(long sequence, decimal registerKwh, DateTimeOffset readAt) =>
        _store.SaveAsync(new MeterReading(MeterId, sequence, registerKwh, 450m, readAt));

    private static Bill BillFrom(decimal opening, decimal closing) => new()
    {
        MeterId = MeterId,
        TariffPlanId = "standard",
        OpeningRegisterKwh = opening,
        ClosingRegisterKwh = closing,
        PeriodKwh = closing - opening,
        EffectivePencePerKwh = 28.5m,
        EnergyPence = decimal.Round((closing - opening) * 28.5m, 2),
        StandingChargePence = 371m,
        NetAmountPence = 727.25m,
        VatRate = 0.05m,
        VatPence = 36.36m,
        AmountDue = 763.61m,
        Currency = "GBP",
        Bands = new[]
        {
            new BillBand("Standard", "00:00-24:00", 28.5m, closing - opening, decimal.Round((closing - opening) * 28.5m, 2)),
        },
        PeriodStartUtc = Start,
        GeneratedAtUtc = End,
    };
}
