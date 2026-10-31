using SmartMeter.Server.Transport;
using Xunit;

namespace SmartMeter.Server.Tests.Transport;

public class MeterSessionTrackerTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 31, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static MeterSessionTracker NewTracker() => new(new FixedTimeProvider());

    [Fact]
    public void OpeningASessionCountsTheMeterAsConnected()
    {
        var tracker = NewTracker();

        var session = tracker.Open("MTR-0001", "MTR-0001", "127.0.0.1:5000");

        Assert.True(tracker.IsConnected("MTR-0001"));
        Assert.Equal(1, tracker.ConnectedCount);
        Assert.Equal(Now, session.ConnectedAtUtc);
        Assert.Equal("127.0.0.1:5000", session.Endpoint);
    }

    [Fact]
    public void ClosingASessionRemovesItAndReturnsIt()
    {
        var tracker = NewTracker();
        tracker.Open("MTR-0001", "MTR-0001", "127.0.0.1:5000");

        var closed = tracker.Close("MTR-0001", "MTR-0001");

        Assert.NotNull(closed);
        Assert.Equal("MTR-0001", closed!.MeterId);
        Assert.False(tracker.IsConnected("MTR-0001"));
        Assert.Equal(0, tracker.ConnectedCount);
    }

    [Fact]
    public void ClosingAMeterThatIsNotConnectedReturnsNull()
    {
        var tracker = NewTracker();

        Assert.Null(tracker.Close("MTR-0001", "MTR-0001"));
    }

    [Fact]
    public void ReconnectingReplacesTheEarlierSession()
    {
        var tracker = NewTracker();
        tracker.Open("MTR-0001", "MTR-0001", "127.0.0.1:5000");

        tracker.Open("MTR-0001", "MTR-0001", "127.0.0.1:6000");

        Assert.Equal(1, tracker.ConnectedCount);
        var session = Assert.Single(tracker.Snapshot());
        Assert.Equal("127.0.0.1:6000", session.Endpoint);
    }

    [Fact]
    public void ClosingWithAnUnknownClientIdLeavesTheSessionAlone()
    {
        var tracker = NewTracker();
        tracker.Open("MTR-0001", "MTR-0001", "127.0.0.1:5000");

        Assert.Null(tracker.Close("MTR-0001", "someone-else"));
        Assert.True(tracker.IsConnected("MTR-0001"));
    }

    [Fact]
    public void SnapshotIsOrderedByMeterId()
    {
        var tracker = NewTracker();
        tracker.Open("MTR-0003", "MTR-0003", null);
        tracker.Open("MTR-0001", "MTR-0001", null);
        tracker.Open("MTR-0002", "MTR-0002", null);

        Assert.Equal(
            new[] { "MTR-0001", "MTR-0002", "MTR-0003" },
            tracker.Snapshot().Select(session => session.MeterId));
    }

    [Fact]
    public void OpeningWithoutAMeterIdIsRejected()
    {
        var tracker = NewTracker();

        Assert.Throws<ArgumentException>(() => tracker.Open("", "MTR-0001", null));
    }
}
