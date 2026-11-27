using SmartMeter.Server.Configuration;
using SmartMeter.Server.Domain;
using Xunit;

namespace SmartMeter.Server.Tests.Domain;

// The billing rules, each checked against a figure worked out by hand (not copied from the code).
// Prices are the same as the real config: 28.5p per kWh, 53p standing charge per day, 5% VAT.
// Covers the brief: "The server will calculate a bill based on the current electricity price".
public class BillingRulesTests
{
    private readonly BillingService _billing = new BillingService(new BillingOptions
    {
        PricePencePerKwh = 28.5m,
        StandingChargePencePerDay = 53m,
        VatRate = 0.05m,
    });

    private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero);

    private Bill BillFor(decimal fromKwh, decimal toKwh, DateTimeOffset from, DateTimeOffset to)
    {
        Meter meter = new Meter("MTR-0001", "standard");
        MeterReading previous = new MeterReading("MTR-0001", 1, fromKwh, 400m, from);
        MeterReading current = new MeterReading("MTR-0001", 2, toKwh, 400m, to);
        return _billing.CreateBill(meter, previous, current);
    }

    [Fact]
    public void VatIsChargedOnEnergyPlusStandingChargeNotJustEnergy()
    {
        // 10 kWh over 2 days.
        // Energy:   10 x 28.5       = 285.00
        // Standing: 2 x 53          = 106.00
        // Net:      285.00 + 106.00 = 391.00
        // VAT:      391.00 x 5%     = 19.55   (if VAT was only on energy it would wrongly be 14.25)
        // Total:    391.00 + 19.55  = 410.55
        Bill bill = BillFor(100m, 110m, Start, Start.AddDays(2));

        Assert.Equal(285.00m, bill.EnergyPence);
        Assert.Equal(106.00m, bill.StandingChargePence);
        Assert.Equal(391.00m, bill.NetAmountPence);
        Assert.Equal(19.55m, bill.VatPence);
        Assert.Equal(410.55m, bill.AmountDue);
    }

    [Fact]
    public void LessThanADayStillPaysOneFullDayOfStandingCharge()
    {
        // 1 kWh in half an hour.
        // Energy:   1 x 28.5        = 28.50
        // Standing: 1 day x 53      = 53.00
        // Net:                      = 81.50
        // VAT:      81.50 x 5%      = 4.075, rounds up to 4.08
        // Total:                    = 85.58
        Bill bill = BillFor(100m, 101m, Start, Start.AddMinutes(30));

        Assert.Equal(53.00m, bill.StandingChargePence);
        Assert.Equal(4.08m, bill.VatPence);
        Assert.Equal(85.58m, bill.AmountDue);
    }

    [Fact]
    public void JustOverADayPaysTwoDaysOfStandingCharge()
    {
        // Nothing used over 25 hours, so 2 days of standing charge.
        // Standing: 2 x 53          = 106.00
        // VAT:      106.00 x 5%     = 5.30
        // Total:                    = 111.30
        Bill bill = BillFor(100m, 100m, Start, Start.AddHours(25));

        Assert.Equal(0m, bill.EnergyPence);
        Assert.Equal(106.00m, bill.StandingChargePence);
        Assert.Equal(5.30m, bill.VatPence);
        Assert.Equal(111.30m, bill.AmountDue);
    }

    [Fact]
    public void ReadingsEitherSideOfMidnightAreChargedOneDayNotTwo()
    {
        // 2 kWh between 23:30 and 00:30 the next day - only one hour, so one day of standing charge.
        // Energy:   2 x 28.5        = 57.00
        // Standing: 1 x 53          = 53.00
        // Net:                      = 110.00
        // VAT:      110.00 x 5%     = 5.50
        // Total:                    = 115.50
        DateTimeOffset beforeMidnight = new DateTimeOffset(2026, 11, 10, 23, 30, 0, TimeSpan.Zero);
        Bill bill = BillFor(100m, 102m, beforeMidnight, beforeMidnight.AddHours(1));

        Assert.Equal(57.00m, bill.EnergyPence);
        Assert.Equal(53.00m, bill.StandingChargePence);
        Assert.Equal(115.50m, bill.AmountDue);
    }

    [Fact]
    public void AVeryLargeJumpIsStillBilledExactly()
    {
        // 10,000 kWh over 30 days.
        // Energy:   10000 x 28.5    = 285000.00
        // Standing: 30 x 53         = 1590.00
        // Net:                      = 286590.00
        // VAT:      286590.00 x 5%  = 14329.50
        // Total:                    = 300919.50
        Bill bill = BillFor(100m, 10100m, Start, Start.AddDays(30));

        Assert.Equal(285000.00m, bill.EnergyPence);
        Assert.Equal(1590.00m, bill.StandingChargePence);
        Assert.Equal(14329.50m, bill.VatPence);
        Assert.Equal(300919.50m, bill.AmountDue);
    }

    [Fact]
    public void HalfPenniesRoundUp()
    {
        // 0.01 kWh in one day.
        // Energy:   0.01 x 28.5     = 0.285, rounds up to 0.29 (not down to 0.28)
        // Net:      0.29 + 53.00    = 53.29
        // VAT:      53.29 x 5%      = 2.6645, rounds to 2.66
        // Total:                    = 55.95
        Bill bill = BillFor(100m, 100.01m, Start, Start.AddDays(1));

        Assert.Equal(0.29m, bill.EnergyPence);
        Assert.Equal(2.66m, bill.VatPence);
        Assert.Equal(55.95m, bill.AmountDue);
    }

    [Fact]
    public void TheBillsOwnNumbersAddUp()
    {
        Bill bill = BillFor(100m, 110m, Start, Start.AddDays(2));

        Assert.Equal(bill.EnergyPence + bill.StandingChargePence, bill.NetAmountPence);
        Assert.Equal(bill.NetAmountPence + bill.VatPence, bill.AmountDue);
        Assert.Equal(10m, bill.PeriodKwh);
        Assert.Equal(28.50m, bill.EffectivePencePerKwh);
        BillBand band = Assert.Single(bill.Bands);
        Assert.Equal(bill.EnergyPence, band.EnergyPence);
        Assert.Equal("GBP", bill.Currency);
    }

    [Fact]
    public void ARegisterThatGoesBackwardsIsRefused()
    {
        Assert.Throws<InvalidOperationException>(() => BillFor(100m, 99m, Start, Start.AddDays(1)));
    }
}
