using SmartMeter.Server.Domain;
using SmartMeter.Server.Storage;
using Xunit;

namespace SmartMeter.Server.Tests.Storage;

public sealed class InMemoryRepositoriesTests
{
    private readonly InMemoryRepositories _store = new();

    [Fact]
    public async Task MeterSaveReplacesOnlyTheMatchingMeter()
    {
        IMeterRepository meters = _store;
        Assert.Null(await meters.GetByIdAsync("MTR-0001"));
        await meters.SaveAsync(new Meter("MTR-0001", "standard"));
        await meters.SaveAsync(new Meter("MTR-0002", "night"));
        await meters.SaveAsync(new Meter("MTR-0001", "peak"));

        Assert.Equal("peak", (await meters.GetByIdAsync("MTR-0001"))?.TariffPlanId);
        Assert.Equal("night", (await meters.GetByIdAsync("MTR-0002"))?.TariffPlanId);
    }

    [Fact]
    public async Task ReadingsAreMeterScopedAndReturnedInInsertionOrder()
    {
        IMeterReadingRepository readings = _store;
        var first = Reading("MTR-0001", 1);
        var second = Reading("MTR-0001", 2);
        await readings.SaveAsync(first);
        var snapshot = await readings.GetByMeterAsync("MTR-0001");
        await readings.SaveAsync(Reading("MTR-0002", 1));
        await readings.SaveAsync(second);

        Assert.Equal(new[] { first, second }, await readings.GetByMeterAsync("MTR-0001"));
        Assert.Equal(new[] { first }, snapshot);
        Assert.Equal(second, await readings.GetLatestAsync("MTR-0001"));
        Assert.Null(await readings.GetLatestAsync("MTR-9999"));
        Assert.Empty(await readings.GetByMeterAsync("MTR-9999"));
    }

    [Fact]
    public async Task DuplicateReadingSequenceIsRejectedPerMeter()
    {
        IMeterReadingRepository readings = _store;
        await readings.SaveAsync(Reading("MTR-0001", 7));
        await Assert.ThrowsAsync<InvalidOperationException>(() => readings.SaveAsync(Reading("MTR-0001", 7)));
        await readings.SaveAsync(Reading("MTR-0002", 7));
        Assert.Single(await readings.GetByMeterAsync("MTR-0001"));
    }

    [Fact]
    public async Task RejectionUpdatesOutcomeButKeepsLastSuccessfulBill()
    {
        IReadingOutcomeRepository outcomes = _store;
        var bill = NewBill("MTR-0001");
        await outcomes.SaveAsync(new ReadingOutcome { MeterId = "MTR-0001", Sequence = 1, Accepted = true, Bill = bill });
        await outcomes.SaveAsync(new ReadingOutcome { MeterId = "MTR-0001", Sequence = 2, Accepted = false, ErrorCode = "STALE_REGISTER" });

        Assert.Equal("STALE_REGISTER", (await outcomes.GetLatestOutcomeAsync("MTR-0001"))?.ErrorCode);
        Assert.Equal(bill.AmountDue, (await outcomes.GetLatestBillAsync("MTR-0001"))?.AmountDue);
        Assert.Null(await outcomes.GetLatestOutcomeAsync("MTR-0002"));
        Assert.Null(await outcomes.GetLatestBillAsync("MTR-0002"));
    }

    [Fact]
    public async Task StoredBillsDoNotShareMutableBandListsWithCallers()
    {
        IReadingOutcomeRepository outcomes = _store;
        var bands = new List<BillBand> { new("Day", "day", 20m, 1m, 20m) };
        await outcomes.SaveAsync(new ReadingOutcome
        {
            MeterId = "MTR-0001", Sequence = 1, Accepted = true,
            Bill = NewBill("MTR-0001") with { Bands = bands }
        });
        bands.Clear();

        var retrieved = await outcomes.GetLatestBillAsync("MTR-0001");
        Assert.Single(retrieved!.Bands);
        Assert.NotSame(bands, retrieved.Bands);
    }

    [Fact]
    public async Task CancelledOperationsDoNotMutateTheStore()
    {
        IMeterRepository meters = _store;
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            meters.SaveAsync(new Meter("MTR-0001", "standard"), source.Token));
        Assert.Null(await meters.GetByIdAsync("MTR-0001"));
    }

    private static MeterReading Reading(string meterId, long sequence) =>
        new(meterId, sequence, sequence, 500m, DateTimeOffset.Parse("2026-10-09T10:00:00Z"));

    private static Bill NewBill(string meterId) => new()
    {
        MeterId = meterId, TariffPlanId = "standard", OpeningRegisterKwh = 0m,
        ClosingRegisterKwh = 1m, PeriodKwh = 1m, EffectivePencePerKwh = 20m,
        EnergyPence = 20m, StandingChargePence = 30m, NetAmountPence = 50m,
        VatRate = 0.05m, VatPence = 2.5m, AmountDue = 52.5m, Currency = "GBP",
        Bands = Array.Empty<BillBand>(), PeriodStartUtc = DateTimeOffset.Parse("2026-10-09T09:00:00Z"),
        GeneratedAtUtc = DateTimeOffset.Parse("2026-10-09T10:00:00Z")
    };
}
