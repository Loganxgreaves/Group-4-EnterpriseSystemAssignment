using System.Reflection;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using Xunit;

namespace SmartMeter.Integration.Tests;

public class ProtocolContractTests
{
    private static readonly DateTimeOffset SomeTime = new(2026, 10, 23, 14, 30, 15, 250, TimeSpan.Zero);

    private static ReadingSubmit SampleReading() => new()
    {
        Sequence = 42,
        RegisterKwh = 12345.678m,
        InstantaneousWatts = 512.5m,
        ReadAtUtc = SomeTime,
    };

    private static BillPayload SampleBill() => new()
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
        Bands =
        [
            new BillBandPayload
            {
                DisplayName = "Night",
                Window = "00:30-07:30",
                PricePencePerKwh = 13.65m,
                PeriodKwh = 1.000m,
                EnergyPence = 13.65m,
            },
            new BillBandPayload
            {
                DisplayName = "Day",
                Window = "07:30-00:30",
                PricePencePerKwh = 23.97m,
                PeriodKwh = 1.500m,
                EnergyPence = 35.96m,
            },
        ],
        PeriodStartUtc = SomeTime.AddMinutes(-30),
        GeneratedAtUtc = SomeTime,
    };

    private static GridAlertPayload SampleAlert() => new()
    {
        AlertId = "ALERT-001",
        Severity = AlertSeverity.Critical,
        Message = "Grid frequency low, please reduce usage",
        RaisedAtUtc = SomeTime,
    };

    private static ErrorPayload SampleError() => new()
    {
        Code = ErrorCodes.StaleRegister,
        Message = "Register went backwards",
    };

    private static T RoundTrip<T>(T value)
    {
        var json = MeterJson.Serialize(value);
        Assert.True(MeterJson.TryDeserialize<T>(json, out var back));
        Assert.NotNull(back);
        return back;
    }

    [Fact]
    public void Reading_survives_object_to_json_to_object()
    {
        var original = SampleReading();

        Assert.Equal(original, RoundTrip(original));
    }

    [Fact]
    public void Grid_alert_survives_object_to_json_to_object()
    {
        var original = SampleAlert();

        Assert.Equal(original, RoundTrip(original));
    }

    [Fact]
    public void Error_survives_object_to_json_to_object()
    {
        var original = SampleError();

        Assert.Equal(original, RoundTrip(original));
    }

    [Fact]
    public void Bill_request_survives_object_to_json_to_object()
    {
        var original = new BillGet();

        Assert.Equal(original, RoundTrip(original));
    }

    [Fact]
    public void Bill_survives_object_to_json_to_object()
    {
        var original = SampleBill();

        var back = RoundTrip(original);
        var noBands = Array.Empty<BillBandPayload>();

        Assert.Equal(original with { Bands = noBands }, back with { Bands = noBands });
        Assert.Equal<BillBandPayload>(original.Bands, back.Bands);
    }

    [Fact]
    public void Reading_survives_json_to_object_to_json()
    {
        AssertJsonRoundTrip(SampleReading());
    }

    [Fact]
    public void Bill_survives_json_to_object_to_json()
    {
        AssertJsonRoundTrip(SampleBill());
    }

    [Fact]
    public void Grid_alert_survives_json_to_object_to_json()
    {
        AssertJsonRoundTrip(SampleAlert());
    }

    [Fact]
    public void Error_survives_json_to_object_to_json()
    {
        AssertJsonRoundTrip(SampleError());
    }

    [Fact]
    public void Bill_request_survives_json_to_object_to_json()
    {
        AssertJsonRoundTrip(new BillGet());
    }

    private static void AssertJsonRoundTrip<T>(T sample)
    {
        var json = MeterJson.Serialize(sample);

        Assert.True(MeterJson.TryDeserialize<T>(json, out var parsed));

        Assert.Equal(json, MeterJson.Serialize(parsed));
    }

    [Fact]
    public void Field_names_on_the_wire_are_camel_case()
    {
        var json = MeterJson.Serialize(SampleReading());

        Assert.Contains("\"sequence\":", json);
        Assert.Contains("\"registerKwh\":", json);
        Assert.Contains("\"instantaneousWatts\":", json);
        Assert.Contains("\"readAtUtc\":", json);
        Assert.DoesNotContain("\"RegisterKwh\"", json);
    }

    [Fact]
    public void Decimal_values_keep_their_precision()
    {
        var back = RoundTrip(SampleReading());

        Assert.Equal(12345.678m, back.RegisterKwh);
    }

    [Fact]
    public void Times_keep_their_offset_and_milliseconds()
    {
        var sent = SampleReading() with { ReadAtUtc = new DateTimeOffset(2026, 3, 29, 1, 59, 59, 999, TimeSpan.FromHours(1)) };

        var back = RoundTrip(sent);

        Assert.Equal(sent.ReadAtUtc, back.ReadAtUtc);
        Assert.Equal(sent.ReadAtUtc.Offset, back.ReadAtUtc.Offset);
    }

    [Theory]
    [InlineData(AlertSeverity.Advisory)]
    [InlineData(AlertSeverity.Warning)]
    [InlineData(AlertSeverity.Critical)]
    public void Every_alert_severity_survives_the_wire(AlertSeverity severity)
    {
        var back = RoundTrip(SampleAlert() with { Severity = severity });

        Assert.Equal(severity, back.Severity);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("{not json")]
    [InlineData("[1,2,3]")]
    [InlineData("\"just a string\"")]
    public void Rubbish_is_rejected_rather_than_thrown(string json)
    {
        Assert.False(MeterJson.TryDeserialize<ReadingSubmit>(json, out _));
    }

    [Fact]
    public void Null_input_is_rejected()
    {
        Assert.False(MeterJson.TryDeserialize<ReadingSubmit>(null, out _));
    }

    [Fact]
    public void A_reading_with_a_missing_field_is_rejected()
    {
        const string missingSequence = """{"registerKwh":1.5,"instantaneousWatts":300,"readAtUtc":"2026-10-23T14:30:00+00:00"}""";

        Assert.False(MeterJson.TryDeserialize<ReadingSubmit>(missingSequence, out _));
    }

    [Fact]
    public void A_reading_with_the_wrong_type_is_rejected()
    {
        const string wrongType = """{"sequence":"forty-two","registerKwh":1.5,"instantaneousWatts":300,"readAtUtc":"2026-10-23T14:30:00+00:00"}""";

        Assert.False(MeterJson.TryDeserialize<ReadingSubmit>(wrongType, out _));
    }

    [Fact]
    public void Error_codes_are_all_filled_in_and_unique()
    {
        var codes = typeof(ErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

        Assert.NotEmpty(codes);
        Assert.All(codes, code => Assert.False(string.IsNullOrWhiteSpace(code)));
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }
}
