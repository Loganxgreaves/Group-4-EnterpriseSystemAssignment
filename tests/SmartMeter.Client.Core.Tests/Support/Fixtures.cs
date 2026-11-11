using SmartMeter.Client.Core.Generation;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.Tests.Support;

// Ready-made test data, so every test uses the same meters, readings and bills.

public static class MeterFixtures
{
    public const string MeterId = "MTR-0001";

    // MTR-0001 up to MTR-0012, for the twelve-meter tests.
    public static List<string> TwelveMeterIds()
    {
        List<string> ids = new List<string>();
        for (int number = 1; number <= 12; number++)
        {
            ids.Add("MTR-" + number.ToString("0000", System.Globalization.CultureInfo.InvariantCulture));
        }

        return ids;
    }
}

public static class ReadingFixtures
{
    public static MeterReadingDraft Reading()
    {
        MeterReadingDraft reading = new MeterReadingDraft();
        reading.MeterId = MeterFixtures.MeterId;
        reading.ReadingValue = 1000.25;
        reading.PowerWatts = 450;
        reading.Timestamp = TestTimeProvider.DefaultStart.UtcDateTime;
        return reading;
    }
}

public static class BillFixtures
{
    public const decimal UnitRatePence = 24.50m;
    public const decimal StandingChargePence = 53.35m;
    public const decimal VatRate = 0.05m;
    public const decimal OpeningRegisterKwh = 1000.000m;

    // A simple one-rate bill where all the numbers add up.
    // All the money amounts, including AmountDue, are in pence.
    public static BillPayload SingleRateBill(string meterId, decimal closingRegisterKwh, DateTimeOffset generatedAt)
    {
        decimal kwhUsed = closingRegisterKwh - OpeningRegisterKwh;
        decimal energyPence = Math.Round(kwhUsed * UnitRatePence, 2);
        decimal netPence = energyPence + StandingChargePence;
        decimal vatPence = Math.Round(netPence * VatRate, 2);

        BillBandPayload allDay = new BillBandPayload
        {
            DisplayName = "All day",
            Window = "00:00-24:00",
            PricePencePerKwh = UnitRatePence,
            PeriodKwh = kwhUsed,
            EnergyPence = energyPence,
        };

        return new BillPayload
        {
            MeterId = meterId,
            TariffPlanId = "single-rate",
            OpeningRegisterKwh = OpeningRegisterKwh,
            ClosingRegisterKwh = closingRegisterKwh,
            PeriodKwh = kwhUsed,
            EffectivePencePerKwh = UnitRatePence,
            EnergyPence = energyPence,
            StandingChargePence = StandingChargePence,
            NetAmountPence = netPence,
            VatRate = VatRate,
            VatPence = vatPence,
            AmountDue = netPence + vatPence,
            Currency = "GBP",
            Bands = new List<BillBandPayload> { allDay },
            PeriodStartUtc = generatedAt.AddDays(-1),
            GeneratedAtUtc = generatedAt,
        };
    }

    // The bill the fake server sends back after a reading.
    public static BillPayload ForReading(MeterReadingDraft reading)
    {
        decimal closing = Math.Round((decimal)reading.ReadingValue, 3);
        DateTime timestampUtc = DateTime.SpecifyKind(reading.Timestamp, DateTimeKind.Utc);
        return SingleRateBill(reading.MeterId, closing, new DateTimeOffset(timestampUtc));
    }
}
