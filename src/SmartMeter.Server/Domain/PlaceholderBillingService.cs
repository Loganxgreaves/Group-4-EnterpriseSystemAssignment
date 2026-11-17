using System;

namespace SmartMeter.Server.Domain;

/// <summary>
/// Temporary single-rate billing so the reading-to-bill path can be run and demonstrated
/// before #17 lands. Delete this when the real BillingService arrives: tariff plans, bands,
/// Economy 7 splits and standing-charge rules live there, and the rules should be written
/// in docs/architecture.md 8.3 and 8.4 first.
/// </summary>
public sealed class PlaceholderBillingService : IBillingService
{
    private const decimal PencePerKwh = 28.5m;
    private const decimal StandingChargePencePerDay = 53m;
    private const decimal VatRate = 0.05m;
    private const string Currency = "GBP";
    private const string BandName = "Standard";
    private const string BandWindow = "00:00-24:00";

    private readonly TimeProvider _timeProvider;

    public PlaceholderBillingService(TimeProvider? timeProvider = null) =>
        _timeProvider = timeProvider ?? TimeProvider.System;

    public Bill CreateBill(Meter meter, MeterReading previousReading, MeterReading current)
    {
        ArgumentNullException.ThrowIfNull(meter);
        ArgumentNullException.ThrowIfNull(previousReading);
        ArgumentNullException.ThrowIfNull(current);

        var periodKwh = current.RegisterKwh - previousReading.RegisterKwh;
        if (periodKwh < 0)
        {
            // Reading validation (#13) is supposed to reject this before billing sees it.
            throw new InvalidOperationException(
                $"The register went backwards for meter '{current.MeterId}'.");
        }

        var days = Math.Max(1, (int)Math.Ceiling((current.ReadAtUtc - previousReading.ReadAtUtc).TotalDays));
        var energyPence = Round(periodKwh * PencePerKwh);
        var standingChargePence = Round(StandingChargePencePerDay * days);
        var netAmountPence = energyPence + standingChargePence;
        var vatPence = Round(netAmountPence * VatRate);

        return new Bill
        {
            MeterId = meter.MeterId,
            TariffPlanId = meter.TariffPlanId,
            OpeningRegisterKwh = previousReading.RegisterKwh,
            ClosingRegisterKwh = current.RegisterKwh,
            PeriodKwh = periodKwh,
            EffectivePencePerKwh = periodKwh == 0m ? 0m : Round(energyPence / periodKwh),
            EnergyPence = energyPence,
            StandingChargePence = standingChargePence,
            NetAmountPence = netAmountPence,
            VatRate = VatRate,
            VatPence = vatPence,
            AmountDue = netAmountPence + vatPence,
            Currency = Currency,
            Bands = new[]
            {
                new BillBand(BandName, BandWindow, PencePerKwh, periodKwh, energyPence),
            },
            PeriodStartUtc = previousReading.ReadAtUtc,
            GeneratedAtUtc = _timeProvider.GetUtcNow(),
        };
    }

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
