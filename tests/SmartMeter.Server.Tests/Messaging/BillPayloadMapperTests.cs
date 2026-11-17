using SmartMeter.Contracts.Messages;
using SmartMeter.Server.Domain;
using SmartMeter.Server.Messaging;
using Xunit;

namespace SmartMeter.Server.Tests.Messaging;

public class BillPayloadMapperTests
{
    private static Bill SampleBill(IReadOnlyList<BillBand>? bands = null) => new()
    {
        MeterId = "MTR-0001",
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
        Bands = bands ?? new[]
        {
            new BillBand("Day", "06:30-00:30", 34.5m, 8m, 276m),
            new BillBand("Night", "00:30-06:30", 12.5m, 4.5m, 56.25m),
        },
        PeriodStartUtc = new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero),
        GeneratedAtUtc = new DateTimeOffset(2026, 11, 17, 9, 0, 2, TimeSpan.Zero),
    };

    [Fact]
    public void CopiesEveryField()
    {
        var bill = SampleBill();

        var payload = BillPayloadMapper.ToBillPayload(bill);

        Assert.Equal(bill.MeterId, payload.MeterId);
        Assert.Equal(bill.TariffPlanId, payload.TariffPlanId);
        Assert.Equal(bill.OpeningRegisterKwh, payload.OpeningRegisterKwh);
        Assert.Equal(bill.ClosingRegisterKwh, payload.ClosingRegisterKwh);
        Assert.Equal(bill.PeriodKwh, payload.PeriodKwh);
        Assert.Equal(bill.EffectivePencePerKwh, payload.EffectivePencePerKwh);
        Assert.Equal(bill.EnergyPence, payload.EnergyPence);
        Assert.Equal(bill.StandingChargePence, payload.StandingChargePence);
        Assert.Equal(bill.NetAmountPence, payload.NetAmountPence);
        Assert.Equal(bill.VatRate, payload.VatRate);
        Assert.Equal(bill.VatPence, payload.VatPence);
        Assert.Equal(bill.AmountDue, payload.AmountDue);
        Assert.Equal(bill.Currency, payload.Currency);
        Assert.Equal(bill.PeriodStartUtc, payload.PeriodStartUtc);
        Assert.Equal(bill.GeneratedAtUtc, payload.GeneratedAtUtc);
    }

    [Fact]
    public void MapsEveryBandInOrder()
    {
        var bill = SampleBill();

        var payload = BillPayloadMapper.ToBillPayload(bill);

        Assert.Equal(2, payload.Bands.Count);
        Assert.Equal("Day", payload.Bands[0].DisplayName);
        Assert.Equal("06:30-00:30", payload.Bands[0].Window);
        Assert.Equal(34.5m, payload.Bands[0].PricePencePerKwh);
        Assert.Equal(8m, payload.Bands[0].PeriodKwh);
        Assert.Equal(276m, payload.Bands[0].EnergyPence);
        Assert.Equal("Night", payload.Bands[1].DisplayName);
        Assert.Equal(4.5m, payload.Bands[1].PeriodKwh);
    }

    [Fact]
    public void BandsAreACopySoLaterChangesToTheBillDoNotLeakIntoThePayload()
    {
        var bands = new List<BillBand> { new("Day", "06:30-00:30", 34.5m, 8m, 276m) };
        var bill = SampleBill(bands);

        var payload = BillPayloadMapper.ToBillPayload(bill);
        bands.Add(new BillBand("Night", "00:30-06:30", 12.5m, 4.5m, 56.25m));

        Assert.Single(payload.Bands);
    }

    [Fact]
    public void ABillWithNoBandsMapsToNoBands()
    {
        var bill = SampleBill(Array.Empty<BillBand>());

        var payload = BillPayloadMapper.ToBillPayload(bill);

        Assert.Empty(payload.Bands);
    }
}
