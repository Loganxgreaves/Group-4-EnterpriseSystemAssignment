using SmartMeter.Contracts;
using Xunit;

namespace SmartMeter.Server.Tests.Contracts;

public class MeterTopicsTests
{
    private const string ValidId = "MTR-0001";

    [Fact]
    public void Reading_topic_is_built_from_the_meter_id()
    {
        Assert.Equal("meters/MTR-0001/reading", MeterTopics.GetStringForReadingByMeterId(ValidId));
    }

    [Fact]
    public void Bill_topic_is_built_from_the_meter_id()
    {
        Assert.Equal("meters/MTR-0001/bill", MeterTopics.GetStringForBillingByMeterId(ValidId));
    }

    [Fact]
    public void Bill_request_topic_is_built_from_the_meter_id()
    {
        Assert.Equal("meters/MTR-0001/bill/get", MeterTopics.GetStringForGettingBillByMeterId(ValidId));
    }

    [Fact]
    public void Error_topic_is_built_from_the_meter_id()
    {
        Assert.Equal("meters/MTR-0001/error", MeterTopics.GetStringForCheckingErrorsByMeterId(ValidId));
    }

    [Fact]
    public void Status_topic_is_built_from_the_meter_id()
    {
        Assert.Equal("meters/MTR-0001/status", MeterTopics.GetStringForCheckingStatusOfMeterByMeterId(ValidId));
    }

    [Fact]
    public void Grid_alert_topic_is_fixed()
    {
        Assert.Equal("grid/alerts", MeterTopics.GridAlert);
    }

    [Theory]
    [InlineData("")]
    [InlineData("MTR-1")]
    [InlineData("MTR-00001")]
    [InlineData("mtr-0001")]
    [InlineData("MTR-000A")]
    [InlineData(" MTR-0001")]
    [InlineData("MTR-0001 ")]
    [InlineData("+")]
    [InlineData("#")]
    [InlineData("MTR-0001/reading")]
    public void Every_builder_rejects_a_bad_meter_id(string badId)
    {
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForReadingByMeterId(badId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForBillingByMeterId(badId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForGettingBillByMeterId(badId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForCheckingErrorsByMeterId(badId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForCheckingStatusOfMeterByMeterId(badId));
    }

    [Fact]
    public void A_null_meter_id_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForReadingByMeterId(null!));
    }

    [Theory]
    [InlineData("reading")]
    [InlineData("bill")]
    [InlineData("bill/get")]
    [InlineData("error")]
    [InlineData("status")]
    public void A_built_topic_parses_back_to_its_parts(string section)
    {
        var topic = section switch
        {
            "reading" => MeterTopics.GetStringForReadingByMeterId("MTR-0042"),
            "bill" => MeterTopics.GetStringForBillingByMeterId("MTR-0042"),
            "bill/get" => MeterTopics.GetStringForGettingBillByMeterId("MTR-0042"),
            "error" => MeterTopics.GetStringForCheckingErrorsByMeterId("MTR-0042"),
            _ => MeterTopics.GetStringForCheckingStatusOfMeterByMeterId("MTR-0042"),
        };

        var parsed = MeterTopics.TryParseTopic(topic, out var meterId, out var parsedSection);

        Assert.True(parsed);
        Assert.Equal("MTR-0042", meterId);
        Assert.Equal(section, parsedSection);
    }

    [Theory]
    [InlineData("")]
    [InlineData("grid/alerts")]
    [InlineData("meters/MTR-0001")]
    [InlineData("meters/MTR-0001/")]
    [InlineData("meters/+/reading")]
    [InlineData("meters/#/reading")]
    [InlineData("meters/MTR-1/reading")]
    [InlineData("meter/MTR-0001/reading")]
    [InlineData("METERS/MTR-0001/reading")]
    public void A_topic_that_is_not_a_meter_topic_is_not_parsed(string topic)
    {
        var parsed = MeterTopics.TryParseTopic(topic, out var meterId, out var section);

        Assert.False(parsed);
        Assert.Equal("", meterId);
        Assert.Null(section);
    }
}
