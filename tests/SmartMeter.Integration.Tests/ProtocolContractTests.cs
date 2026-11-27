using System.Reflection;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using Xunit;

namespace SmartMeter.Integration.Tests;

// Every message is turned into JSON and back, to check nothing gets lost or changed on the way.
// If someone renames a field on one side, these tests break straight away.
public class ProtocolContractTests
{
    private static readonly DateTimeOffset SomeTime = new DateTimeOffset(2026, 10, 23, 14, 30, 15, 250, TimeSpan.Zero);

    private static ReadingSubmit SampleReading()
    {
        return new ReadingSubmit
        {
            Sequence = 42,
            RegisterKwh = 12345.678m,
            InstantaneousWatts = 512.5m,
            ReadAtUtc = SomeTime,
        };
    }

    private static BillPayload SampleBill()
    {
        BillBandPayload night = new BillBandPayload
        {
            DisplayName = "Night",
            Window = "00:30-07:30",
            PricePencePerKwh = 13.65m,
            PeriodKwh = 1.000m,
            EnergyPence = 13.65m,
        };

        BillBandPayload day = new BillBandPayload
        {
            DisplayName = "Day",
            Window = "07:30-00:30",
            PricePencePerKwh = 23.97m,
            PeriodKwh = 1.500m,
            EnergyPence = 35.96m,
        };

        return new BillPayload
        {
            MeterId = "MTR-0007",
            TariffPlanId = "economy-7",
            OpeningRegisterKwh = 1000.000m,
            ClosingRegisterKwh = 1002.500m,
            PeriodKwh = 2.500m,
            EffectivePencePerKwh = 19.84m,
            EnergyPence = 49.60m,
            StandingChargePence = 53.35m,
            NetAmountPence = 102.95m,
            VatRate = 0.05m,
            VatPence = 5.15m,
            AmountDue = 108.10m,
            Currency = "GBP",
            Bands = new List<BillBandPayload> { night, day },
            PeriodStartUtc = SomeTime.AddMinutes(-30),
            GeneratedAtUtc = SomeTime,
        };
    }

    private static GridAlertPayload SampleAlert(AlertSeverity severity)
    {
        return new GridAlertPayload
        {
            AlertId = "ALERT-001",
            Severity = severity,
            Message = "Grid frequency low, please reduce usage",
            RaisedAtUtc = SomeTime,
        };
    }

    private static ErrorPayload SampleError()
    {
        return new ErrorPayload
        {
            Code = ErrorCodes.StaleRegister,
            Message = "Register went backwards",
        };
    }

    // Turns a message into JSON and back again.
    private static T SendThroughJson<T>(T message)
    {
        string json = MeterJson.Serialize(message);
        bool worked = MeterJson.TryDeserialize<T>(json, out T? back);

        Assert.True(worked);
        Assert.NotNull(back);
        return back;
    }

    // Checks that reading JSON in and writing it out again gives exactly the same JSON.
    private static void AssertJsonComesBackTheSame<T>(T message)
    {
        string json = MeterJson.Serialize(message);
        bool worked = MeterJson.TryDeserialize<T>(json, out T? parsed);

        Assert.True(worked);
        Assert.Equal(json, MeterJson.Serialize(parsed));
    }

    [Fact]
    public void ReadingSurvivesTheTripToJsonAndBack()
    {
        ReadingSubmit original = SampleReading();

        Assert.Equal(original, SendThroughJson(original));
        AssertJsonComesBackTheSame(original);
    }

    [Fact]
    public void GridAlertSurvivesTheTripToJsonAndBack()
    {
        GridAlertPayload original = SampleAlert(AlertSeverity.Critical);

        Assert.Equal(original, SendThroughJson(original));
        AssertJsonComesBackTheSame(original);
    }

    [Fact]
    public void ErrorSurvivesTheTripToJsonAndBack()
    {
        ErrorPayload original = SampleError();

        Assert.Equal(original, SendThroughJson(original));
        AssertJsonComesBackTheSame(original);
    }

    [Fact]
    public void BillRequestSurvivesTheTripToJsonAndBack()
    {
        BillGet original = new BillGet();

        Assert.Equal(original, SendThroughJson(original));
        AssertJsonComesBackTheSame(original);
    }

    [Fact]
    public void BillSurvivesTheTripToJsonAndBack()
    {
        BillPayload original = SampleBill();

        BillPayload back = SendThroughJson(original);

        Assert.Equal(original.MeterId, back.MeterId);
        Assert.Equal(original.TariffPlanId, back.TariffPlanId);
        Assert.Equal(original.OpeningRegisterKwh, back.OpeningRegisterKwh);
        Assert.Equal(original.ClosingRegisterKwh, back.ClosingRegisterKwh);
        Assert.Equal(original.PeriodKwh, back.PeriodKwh);
        Assert.Equal(original.EnergyPence, back.EnergyPence);
        Assert.Equal(original.StandingChargePence, back.StandingChargePence);
        Assert.Equal(original.NetAmountPence, back.NetAmountPence);
        Assert.Equal(original.VatPence, back.VatPence);
        Assert.Equal(original.AmountDue, back.AmountDue);
        Assert.Equal(original.Currency, back.Currency);
        Assert.Equal(original.GeneratedAtUtc, back.GeneratedAtUtc);

        Assert.Equal(2, back.Bands.Count);
        Assert.Equal(original.Bands[0], back.Bands[0]);
        Assert.Equal(original.Bands[1], back.Bands[1]);

        AssertJsonComesBackTheSame(original);
    }

    [Fact]
    public void FieldNamesInTheJsonStartWithALowercaseLetter()
    {
        string json = MeterJson.Serialize(SampleReading());

        Assert.Contains("\"sequence\":", json);
        Assert.Contains("\"registerKwh\":", json);
        Assert.Contains("\"instantaneousWatts\":", json);
        Assert.Contains("\"readAtUtc\":", json);
        Assert.DoesNotContain("\"RegisterKwh\"", json);
    }

    [Fact]
    public void DecimalsKeepAllTheirDigits()
    {
        ReadingSubmit back = SendThroughJson(SampleReading());

        Assert.Equal(12345.678m, back.RegisterKwh);
    }

    [Fact]
    public void TimesKeepTheirTimeZoneAndMilliseconds()
    {
        ReadingSubmit sent = new ReadingSubmit
        {
            Sequence = 1,
            RegisterKwh = 1000m,
            InstantaneousWatts = 300m,
            ReadAtUtc = new DateTimeOffset(2026, 3, 29, 1, 59, 59, 999, TimeSpan.FromHours(1)),
        };

        ReadingSubmit back = SendThroughJson(sent);

        Assert.Equal(sent.ReadAtUtc, back.ReadAtUtc);
        Assert.Equal(sent.ReadAtUtc.Offset, back.ReadAtUtc.Offset);
    }

    [Theory]
    [InlineData(AlertSeverity.Advisory)]
    [InlineData(AlertSeverity.Warning)]
    [InlineData(AlertSeverity.Critical)]
    public void EveryAlertSeveritySurvivesTheTrip(AlertSeverity severity)
    {
        GridAlertPayload back = SendThroughJson(SampleAlert(severity));

        Assert.Equal(severity, back.Severity);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("{not json")]
    [InlineData("[1,2,3]")]
    [InlineData("\"just a string\"")]
    public void RubbishIsRejectedInsteadOfCrashing(string json)
    {
        Assert.False(MeterJson.TryDeserialize<ReadingSubmit>(json, out _));
    }

    [Fact]
    public void NothingAtAllIsRejected()
    {
        Assert.False(MeterJson.TryDeserialize<ReadingSubmit>(null, out _));
    }

    [Fact]
    public void AReadingWithAFieldMissingIsRejected()
    {
        string missingSequence = "{\"registerKwh\":1.5,\"instantaneousWatts\":300,\"readAtUtc\":\"2026-10-23T14:30:00+00:00\"}";

        Assert.False(MeterJson.TryDeserialize<ReadingSubmit>(missingSequence, out _));
    }

    [Fact]
    public void AReadingWithTextWhereANumberShouldBeIsRejected()
    {
        string wrongType = "{\"sequence\":\"forty-two\",\"registerKwh\":1.5,\"instantaneousWatts\":300,\"readAtUtc\":\"2026-10-23T14:30:00+00:00\"}";

        Assert.False(MeterJson.TryDeserialize<ReadingSubmit>(wrongType, out _));
    }

    [Fact]
    public void ErrorCodesAreAllFilledInAndDifferent()
    {
        List<string> codes = new List<string>();
        foreach (FieldInfo field in typeof(ErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.IsLiteral)
            {
                codes.Add((string)field.GetRawConstantValue()!);
            }
        }

        Assert.NotEmpty(codes);
        foreach (string code in codes)
        {
            Assert.False(string.IsNullOrWhiteSpace(code));
        }

        Assert.Equal(codes.Count, codes.Distinct().Count());
    }
}
