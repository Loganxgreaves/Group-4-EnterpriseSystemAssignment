using SmartMeter.Server.Configuration;
using SmartMeter.Server.Domain;
using Xunit;

namespace SmartMeter.Server.Tests.Domain;

public class BillingServiceTests
{
    private static readonly BillingOptions Options = new()
    {
        PricePencePerKwh = 28.5m,
        StandingChargePencePerDay = 53m,
        VatRate = 0.05m,
    };

    private readonly BillingService _billing = new(Options);

    [Fact]
    public void BillsTheWorkedExampleFromTheArchitectureDoc()
    {
        var bill = _billing.CreateBill(
            new Meter("MTR-0001", "standard"),
            Reading(100.0m, "2026-11-10T09:00:00+00:00"),
            Reading(112.5m, "2026-11-17T09:00:00+00:00"));

        Assert.Equal(12.5m, bill.PeriodKwh);
        Assert.Equal(356.25m, bill.EnergyPence);
        Assert.Equal(371m, bill.StandingChargePence);
        Assert.Equal(727.25m, bill.NetAmountPence);
        Assert.Equal(36.36m, bill.VatPence);
        Assert.Equal(763.61m, bill.AmountDue);
        Assert.Single(bill.Bands);
        Assert.Equal(356.25m, bill.Bands[0].EnergyPence);
    }

    [Fact]
    public void ChargesStandingAndVatWhenNothingWasUsed()
    {
        var bill = _billing.CreateBill(
            new Meter("MTR-0001", "standard"),
            Reading(100.0m, "2026-11-10T09:00:00+00:00"),
            Reading(100.0m, "2026-11-11T09:00:00+00:00"));

        Assert.Equal(0m, bill.PeriodKwh);
        Assert.Equal(0m, bill.EnergyPence);
        Assert.Equal(53m, bill.StandingChargePence);
        Assert.Equal(2.65m, bill.VatPence);
        Assert.Equal(55.65m, bill.AmountDue);
    }

    private static MeterReading Reading(decimal registerKwh, string readAtUtc) => new(
        "MTR-0001",
        1,
        registerKwh,
        400m,
        DateTimeOffset.Parse(readAtUtc, System.Globalization.CultureInfo.InvariantCulture));
}
