using SmartMeter.Server.Messaging;
using Xunit;

namespace SmartMeter.Server.Tests.Messaging;

public class TopicContextTests
{
    [Theory]
    [InlineData("meters/MTR-0001/reading", MeterTopicKind.Reading)]
    [InlineData("meters/MTR-0001/bill/get", MeterTopicKind.BillRequest)]
    [InlineData("meters/MTR-0001/bill", MeterTopicKind.Bill)]
    [InlineData("meters/MTR-0001/error", MeterTopicKind.Error)]
    [InlineData("meters/MTR-0001/status", MeterTopicKind.Status)]
    public void ParsesAMeterTopicIntoItsMeterAndKind(string topic, MeterTopicKind expectedKind)
    {
        Assert.True(TopicContext.TryParse(topic, out var context));

        Assert.NotNull(context);
        Assert.Equal("MTR-0001", context!.MeterId);
        Assert.Equal(expectedKind, context.Kind);
        Assert.Equal(topic, context.Topic);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("meters")]
    [InlineData("meters/MTR-0001")]
    [InlineData("meters/MTR-0001/reading/extra")]
    [InlineData("meters/MTR-0001/bill/get/extra")]
    [InlineData("meters/MTR-0001/unknown")]
    [InlineData("meters/MTR-1/reading")]
    [InlineData("meters/MTR-00001/reading")]
    [InlineData("meters/XTR-0001/reading")]
    [InlineData("MTR-0001/reading")]
    [InlineData("grid/alerts")]
    public void RejectsAnythingThatIsNotAMeterTopic(string? topic)
    {
        Assert.False(TopicContext.TryParse(topic, out var context));
        Assert.Null(context);
    }
}
