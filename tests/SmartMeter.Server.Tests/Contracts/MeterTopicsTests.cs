using SmartMeter.Contracts;
using Xunit;

namespace SmartMeter.Server.Tests.Contracts;

// Checks the topic names that meters and the server use to talk to each other.
public class MeterTopicsTests
{
    private const string MeterId = "MTR-0001";

    [Fact]
    public void ReadingTopicIsBuiltFromTheMeterId()
    {
        Assert.Equal("meters/MTR-0001/reading", MeterTopics.GetStringForReadingByMeterId(MeterId));
    }

    [Fact]
    public void BillTopicIsBuiltFromTheMeterId()
    {
        Assert.Equal("meters/MTR-0001/bill", MeterTopics.GetStringForBillingByMeterId(MeterId));
    }

    [Fact]
    public void BillRequestTopicIsBuiltFromTheMeterId()
    {
        Assert.Equal("meters/MTR-0001/bill/get", MeterTopics.GetStringForGettingBillByMeterId(MeterId));
    }

    [Fact]
    public void ErrorTopicIsBuiltFromTheMeterId()
    {
        Assert.Equal("meters/MTR-0001/error", MeterTopics.GetStringForCheckingErrorsByMeterId(MeterId));
    }

    [Fact]
    public void StatusTopicIsBuiltFromTheMeterId()
    {
        Assert.Equal("meters/MTR-0001/status", MeterTopics.GetStringForCheckingStatusOfMeterByMeterId(MeterId));
    }

    [Fact]
    public void GridAlertTopicNeverChanges()
    {
        Assert.Equal("grid/alerts", MeterTopics.GridAlert);
    }

    // "+" and "#" matter most: in MQTT they are wildcards, so letting one into a topic
    // would let a meter listen in on other meters' messages.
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
    public void EveryTopicBuilderRejectsABadMeterId(string badId)
    {
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForReadingByMeterId(badId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForBillingByMeterId(badId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForGettingBillByMeterId(badId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForCheckingErrorsByMeterId(badId));
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForCheckingStatusOfMeterByMeterId(badId));
    }

    [Fact]
    public void ANullMeterIdIsRejected()
    {
        Assert.Throws<ArgumentException>(() => MeterTopics.GetStringForReadingByMeterId(null!));
    }

    [Fact]
    public void AReadingTopicCanBeReadBackIntoItsParts()
    {
        string topic = MeterTopics.GetStringForReadingByMeterId("MTR-0042");

        bool parsed = MeterTopics.TryParseTopic(topic, out string meterId, out string? section);

        Assert.True(parsed);
        Assert.Equal("MTR-0042", meterId);
        Assert.Equal("reading", section);
    }

    [Fact]
    public void ABillRequestTopicCanBeReadBackIntoItsParts()
    {
        string topic = MeterTopics.GetStringForGettingBillByMeterId("MTR-0042");

        bool parsed = MeterTopics.TryParseTopic(topic, out string meterId, out string? section);

        Assert.True(parsed);
        Assert.Equal("MTR-0042", meterId);
        Assert.Equal("bill/get", section);
    }

    [Theory]
    [InlineData("bill")]
    [InlineData("error")]
    [InlineData("status")]
    public void OtherTopicsCanBeReadBackIntoTheirParts(string section)
    {
        string topic = "meters/MTR-0042/" + section;

        bool parsed = MeterTopics.TryParseTopic(topic, out string meterId, out string? parsedSection);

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
    public void ATopicThatIsNotAMeterTopicIsNotReadBack(string topic)
    {
        bool parsed = MeterTopics.TryParseTopic(topic, out string meterId, out string? section);

        Assert.False(parsed);
        Assert.Equal("", meterId);
        Assert.Null(section);
    }
}
