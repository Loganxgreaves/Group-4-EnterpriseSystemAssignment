using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using Xunit;

namespace SmartMeter.Integration.Tests;

public sealed class ContractBoundaryTests
{
    [Theory]
    [InlineData("reading", "meters/MTR-0001/reading")]
    [InlineData("bill", "meters/MTR-0001/bill")]
    [InlineData("bill/get", "meters/MTR-0001/bill/get")]
    [InlineData("error", "meters/MTR-0001/error")]
    [InlineData("status", "meters/MTR-0001/status")]
    public void TopicBuildersRoundTrip(string section, string expected)
    {
        var built = section switch
        {
            "reading" => MeterTopics.GetStringForReadingByMeterId("MTR-0001"),
            "bill" => MeterTopics.GetStringForBillingByMeterId("MTR-0001"),
            "bill/get" => MeterTopics.GetStringForGettingBillByMeterId("MTR-0001"),
            "error" => MeterTopics.GetStringForCheckingErrorsByMeterId("MTR-0001"),
            "status" => MeterTopics.GetStringForCheckingStatusOfMeterByMeterId("MTR-0001"),
            _ => throw new InvalidOperationException()
        };

        Assert.Equal(expected, built);
        Assert.True(MeterTopics.TryParseTopic(built, out var meterId, out var parsedSection));
        Assert.Equal("MTR-0001", meterId);
        Assert.Equal(section, parsedSection);
    }

    [Theory]
    [InlineData("MTR-001")]
    [InlineData("MTR-00001")]
    [InlineData("mtr-0001")]
    [InlineData("MTR-１２３４")]
    [InlineData("MTR-123/")]
    [InlineData("")]
    public void TopicBuildersRejectMalformedMeterIds(string meterId)
    {
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForReadingByMeterId(meterId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForBillingByMeterId(meterId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForGettingBillByMeterId(meterId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForCheckingErrorsByMeterId(meterId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForCheckingStatusOfMeterByMeterId(meterId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("meters/MTR-0001/unknown")]
    [InlineData("meters/MTR-0001/reading/extra")]
    [InlineData("meters/MTR-0001/bill/get/extra")]
    [InlineData("meters/MTR-１２３４/reading")]
    [InlineData("grid/alerts")]
    public void UnknownOrMalformedTopicsAreRejected(string? topic)
    {
        Assert.False(MeterTopics.TryParseTopic(topic, out var meterId, out var section));
        Assert.Equal(string.Empty, meterId);
        Assert.Null(section);
    }

    [Fact]
    public void EveryMessageRoundTripsThroughSharedJson()
    {
        var timestamp = new DateTimeOffset(2026, 10, 30, 12, 34, 56, TimeSpan.Zero);
        AssertRoundTrip(new ReadingSubmit
        {
            Sequence = 42, RegisterKwh = 1234.567m, InstantaneousWatts = 812.5m, ReadAtUtc = timestamp
        });
        AssertRoundTrip(new BillGet());
        var band = new BillBandPayload
        {
            DisplayName = "Day", Window = "07:00-19:00", PricePencePerKwh = 25.5m,
            PeriodKwh = 4.2m, EnergyPence = 107.1m
        };
        AssertRoundTrip(band);
        var bill = new BillPayload
        {
            MeterId = "MTR-0001", TariffPlanId = "standard", OpeningRegisterKwh = 100m,
            ClosingRegisterKwh = 104.2m, PeriodKwh = 4.2m, EffectivePencePerKwh = 25.5m,
            EnergyPence = 107.1m, StandingChargePence = 40m, NetAmountPence = 147.1m,
            VatRate = 0.05m, VatPence = 7.355m, AmountDue = 154.455m,
            Currency = "GBP", Bands = [band], PeriodStartUtc = timestamp.AddDays(-1),
            GeneratedAtUtc = timestamp
        };
        var json = MeterJson.Serialize(bill);
        Assert.True(MeterJson.TryDeserialize<BillPayload>(json, out var returnedBill));
        Assert.NotNull(returnedBill);
        Assert.Equal(bill.MeterId, returnedBill.MeterId);
        Assert.Equal(bill.Bands, returnedBill.Bands);
        Assert.Equal(bill.AmountDue, returnedBill.AmountDue);
        AssertRoundTrip(new ErrorPayload { Code = ErrorCodes.MalformedMessage, Message = "Invalid reading" });
        AssertRoundTrip(new GridAlertPayload
        {
            AlertId = "alert-1", Severity = AlertSeverity.Warning,
            Message = "Several meters disconnected", RaisedAtUtc = timestamp
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{}")]
    public void InvalidReadingJsonIsRejected(string? json)
    {
        Assert.False(MeterJson.TryDeserialize<ReadingSubmit>(json, out _));
    }

    private static void AssertRoundTrip<T>(T message)
    {
        var json = MeterJson.Serialize(message);
        Assert.True(MeterJson.TryDeserialize<T>(json, out var returned));
        Assert.Equal(message, returned);
    }
}
