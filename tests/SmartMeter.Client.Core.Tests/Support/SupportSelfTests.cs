using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Transport;
using SmartMeter.Contracts.Messages;
using Xunit;

namespace SmartMeter.Client.Core.Tests.Support;

// Tests for the fakes themselves. If a fake is wrong, every test that uses it is wrong too.
public class SupportSelfTests
{
    [Fact]
    public async Task ClockOnlyFinishesADelayOnceTimeHasMovedFarEnough()
    {
        TestTimeProvider clock = new TestTimeProvider();
        Task delay = Task.Delay(TimeSpan.FromSeconds(10), clock);

        clock.Advance(TimeSpan.FromSeconds(9));
        Assert.False(delay.IsCompleted);

        clock.Advance(TimeSpan.FromSeconds(1));
        await delay.WaitAsync(Wait.DefaultTimeout);

        Assert.Equal(TestTimeProvider.DefaultStart.AddSeconds(10), clock.GetUtcNow());
    }

    [Fact]
    public void ClockSetsOffTimersEarliestFirst()
    {
        TestTimeProvider clock = new TestTimeProvider();
        List<string> fired = new List<string>();
        using ITimer late = clock.CreateTimer(_ => fired.Add("late"), null, TimeSpan.FromSeconds(20), Timeout.InfiniteTimeSpan);
        using ITimer early = clock.CreateTimer(_ => fired.Add("early"), null, TimeSpan.FromSeconds(5), Timeout.InfiniteTimeSpan);

        clock.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(2, fired.Count);
        Assert.Equal("early", fired[0]);
        Assert.Equal("late", fired[1]);
    }

    [Fact]
    public void ClockRepeatsARepeatingTimer()
    {
        TestTimeProvider clock = new TestTimeProvider();
        int ticks = 0;
        using ITimer timer = clock.CreateTimer(_ => ticks = ticks + 1, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));

        clock.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(3, ticks);
    }

    [Fact]
    public async Task FakeConnectionFollowsItsPlanThenGoesBackToTheDefault()
    {
        FakeMeterConnection connection = new FakeMeterConnection();
        connection.ThenConnect(FakeConnectOutcome.FailTemporarily, FakeConnectOutcome.RefusePermanently);

        await Assert.ThrowsAsync<TemporaryTransportException>(() => connection.ConnectAsync());
        await Assert.ThrowsAsync<PermanentConnectionRefusedException>(() => connection.ConnectAsync());
        await connection.ConnectAsync();

        Assert.True(connection.IsConnected);
        Assert.Equal(3, connection.ConnectAttempts);
    }

    [Fact]
    public async Task FakeConnectionRejectsAReadingSentWhileDisconnected()
    {
        FakeMeterConnection connection = new FakeMeterConnection();

        await Assert.ThrowsAsync<InvalidOperationException>(() => connection.SendReadingAsync(ReadingFixtures.Reading()));
    }

    [Fact]
    public void ScriptedRandomRefusesANumberOutsideTheAskedRange()
    {
        ScriptedRandom random = new ScriptedRandom((min, max) => 99);

        Assert.Throws<ArgumentOutOfRangeException>(() => random.Next(15, 61));
    }

    [Fact]
    public void SameScriptGivesTheSameReadingsEveryTime()
    {
        ReadingGenerator first = ScriptedReadingGenerator.Create(new TestTimeProvider(), new int[] { 20 }, new int[] { 300, 600 });
        ReadingGenerator second = ScriptedReadingGenerator.Create(new TestTimeProvider(), new int[] { 20 }, new int[] { 300, 600 });

        for (int i = 0; i < 5; i++)
        {
            MeterReadingDraft a = first.GenerateReading(MeterFixtures.MeterId);
            MeterReadingDraft b = second.GenerateReading(MeterFixtures.MeterId);
            Assert.Equal(a.PowerWatts, b.PowerWatts);
            Assert.Equal(a.ReadingValue, b.ReadingValue);
        }
    }

    [Fact]
    public void BillFixtureNumbersAddUp()
    {
        BillPayload bill = BillFixtures.SingleRateBill(MeterFixtures.MeterId, 1002.000m, TestTimeProvider.DefaultStart);

        Assert.Equal(2.000m, bill.PeriodKwh);
        Assert.Equal(49.00m, bill.EnergyPence);
        Assert.Equal(bill.EnergyPence + bill.StandingChargePence, bill.NetAmountPence);
        Assert.Equal(Math.Round(bill.NetAmountPence * 0.05m, 2), bill.VatPence);
        Assert.Equal(bill.NetAmountPence + bill.VatPence, bill.AmountDue);

        BillBandPayload band = Assert.Single(bill.Bands);
        Assert.Equal(bill.EnergyPence, band.EnergyPence);
    }
}
