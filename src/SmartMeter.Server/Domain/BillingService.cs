using SmartMeter.Server.Configuration;

namespace SmartMeter.Server.Domain;

/// <summary>
/// Single-rate billing: energy at a configured price, a daily standing charge, then VAT.
/// </summary>
public sealed class BillingService(BillingOptions options, TimeProvider? timeProvider = null) : IBillingService
{
    private const string Currency = "GBP";
    private const string BandName = "Standard";
    private const string BandWindow = "00:00-24:00";

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly BillingOptions _options = options;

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
        var energyPence = Round(periodKwh * _options.PricePencePerKwh);
        var standingChargePence = Round(_options.StandingChargePencePerDay * days);
        var netAmountPence = energyPence + standingChargePence;
        var vatPence = Round(netAmountPence * _options.VatRate);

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
            VatRate = _options.VatRate,
            VatPence = vatPence,
            AmountDue = netAmountPence + vatPence,
            Currency = Currency,
            Bands =
            [
                new BillBand(BandName, BandWindow, _options.PricePencePerKwh, periodKwh, energyPence)
            ],
            PeriodStartUtc = previousReading.ReadAtUtc,
            GeneratedAtUtc = _timeProvider.GetUtcNow(),
        };
    }

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
