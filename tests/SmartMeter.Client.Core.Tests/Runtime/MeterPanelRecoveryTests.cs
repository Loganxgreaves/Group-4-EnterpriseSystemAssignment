using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Resilience;
using SmartMeter.Client.Core.Runtime;
using SmartMeter.Client.Core.Tests.Support;
using SmartMeter.Client.Core.Threading;
using SmartMeter.Client.Core.ViewModels;
using Xunit;

namespace SmartMeter.Client.Core.Tests.Runtime;

public class MeterPanelRecoveryTests
{
    [Fact]
    public async Task KeepsBillStaleAfterDropUntilReconnectBillArrives()
    {
        var clock = new TestTimeProvider();
        var connection = new FakeMeterConnection();
        var generator = ScriptedReadingGenerator.Create(clock, [15]);
        var runner = MeterRunnerFactory.Create(
            MeterFixtures.MeterId,
            connection,
            generator,
            new RetryPolicy(new ScriptedRandom()),
            clock);
        var panel = new MeterPanelViewModel(MeterFixtures.MeterId);
        panel.AttachRunner(runner, new InlineUiDispatcher());

        using var cancellation = new CancellationTokenSource();
        var run = runner.RunAsync(cancellation.Token);
        await clock.WaitForPendingTimersAsync();

        var originalBill = BillFixtures.SingleRateBill(
            MeterFixtures.MeterId,
            1001m,
            TestTimeProvider.DefaultStart);
        connection.PushBill(originalBill);

        Assert.Same(originalBill, panel.LatestBill);
        Assert.False(panel.IsStale);

        connection.FailNextSend();
        clock.Advance(TimeSpan.FromSeconds(15));
        await Wait.UntilAsync(
            () => panel.IsStale && panel.IsDegraded,
            "the current bill to be marked stale and the connection to be degraded");

        Assert.True(panel.HasBill);
        Assert.True(panel.IsDegraded);
        Assert.Same(originalBill, panel.LatestBill);

        await clock.WaitForPendingTimersAsync();
        clock.Advance(TimeSpan.FromSeconds(1));
        await connection.WaitForConnectAttemptsAsync(2);
        await Wait.UntilAsync(
            () => runner.State == ConnectionState.Connected &&
                  !panel.IsDegraded &&
                  panel.Status == "Connected; waiting for an updated bill",
            "the panel to show a reconnected state while waiting for an updated bill");

        Assert.False(panel.IsDegraded);
        Assert.True(panel.IsStale);
        Assert.Same(originalBill, panel.LatestBill);

        var refreshedBill = BillFixtures.SingleRateBill(
            MeterFixtures.MeterId,
            1002m,
            TestTimeProvider.DefaultStart.AddSeconds(16));
        connection.PushBill(refreshedBill);

        Assert.Same(refreshedBill, panel.LatestBill);
        Assert.False(panel.IsStale);
        Assert.Equal("Connected", panel.Status);

        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
    }

    private sealed class InlineUiDispatcher : IUiDispatcher
    {
        public void Post(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            action();
        }
    }
}
