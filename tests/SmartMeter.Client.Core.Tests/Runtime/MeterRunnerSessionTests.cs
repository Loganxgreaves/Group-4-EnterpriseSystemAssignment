using Microsoft.Extensions.Logging;
using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Resilience;
using SmartMeter.Client.Core.Runtime;
using SmartMeter.Client.Core.Tests.Support;
using SmartMeter.Client.Core.Transport;
using SmartMeter.Contracts.Messages;
using Xunit;

namespace SmartMeter.Client.Core.Tests.Runtime;

// Tests the meter's main loop (MeterRunner) using the fakes in Support,
// so no server is needed and no test waits for real time to pass.
public class MeterRunnerSessionTests
{
    private readonly TestTimeProvider _clock = new TestTimeProvider();
    private readonly FakeMeterConnection _connection = new FakeMeterConnection();
    private readonly TestLogger<MeterRunner> _logger = new TestLogger<MeterRunner>();

    // Makes a runner for MTR-0001 that sends a reading every 15 seconds.
    // The retry policy has no random extra delay, so retries wait exactly 1s, 2s, 4s...
    private MeterRunner CreateRunner()
    {
        ReadingGenerator generator = ScriptedReadingGenerator.Create(_clock, new int[] { 15 });
        return CreateRunner(generator);
    }

    private MeterRunner CreateRunner(ReadingGenerator generator)
    {
        RetryPolicy retryPolicy = new RetryPolicy(new ScriptedRandom());
        return new MeterRunner(MeterFixtures.MeterId, _connection, generator, retryPolicy, _clock, _logger);
    }

    // Waits until the runner is waiting on the clock, then moves the clock on.
    private async Task MoveClockForwardAsync(TimeSpan amount)
    {
        await _clock.WaitForPendingTimersAsync();
        _clock.Advance(amount);
    }

    private static async Task StopRunnerAsync(Task runTask, CancellationTokenSource cancellation)
    {
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runTask);
    }

    [Fact]
    public async Task ConnectsAndSendsNothingBeforeTheFirstGapHasPassed()
    {
        MeterRunner runner = CreateRunner();
        using CancellationTokenSource cancellation = new CancellationTokenSource();

        Task run = runner.RunAsync(cancellation.Token);
        await MoveClockForwardAsync(TimeSpan.FromSeconds(14));

        Assert.True(_connection.IsConnected);
        Assert.Equal(ConnectionState.Connected, runner.StateMachine.State);
        Assert.Empty(_connection.SentReadings);

        await StopRunnerAsync(run, cancellation);
    }

    [Fact]
    public async Task SendsAReadingEachTimeTheGapPasses()
    {
        ReadingGenerator generator = ScriptedReadingGenerator.Create(_clock, new int[] { 15, 30 });
        MeterRunner runner = CreateRunner(generator);
        using CancellationTokenSource cancellation = new CancellationTokenSource();

        Task run = runner.RunAsync(cancellation.Token);

        // First reading after 15 seconds.
        await MoveClockForwardAsync(TimeSpan.FromSeconds(15));
        await _connection.WaitForReadingsAsync(1);

        // The next gap is 30 seconds, so after 29 more there is still only one reading.
        await MoveClockForwardAsync(TimeSpan.FromSeconds(29));
        Assert.Single(_connection.SentReadings);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await _connection.WaitForReadingsAsync(2);

        List<MeterReadingDraft> readings = _connection.SentReadings;
        Assert.Equal(MeterFixtures.MeterId, readings[0].MeterId);
        Assert.Equal(MeterFixtures.MeterId, readings[1].MeterId);
        Assert.Equal(TestTimeProvider.DefaultStart.AddSeconds(15).UtcDateTime, readings[0].Timestamp);
        Assert.Equal(TestTimeProvider.DefaultStart.AddSeconds(45).UtcDateTime, readings[1].Timestamp);
        Assert.True(readings[1].ReadingValue > readings[0].ReadingValue);

        await StopRunnerAsync(run, cancellation);
    }

    [Fact]
    public async Task StoppingTheRunnerDisconnectsCleanly()
    {
        MeterRunner runner = CreateRunner();
        using CancellationTokenSource cancellation = new CancellationTokenSource();

        Task run = runner.RunAsync(cancellation.Token);
        await _clock.WaitForPendingTimersAsync();
        await StopRunnerAsync(run, cancellation);

        Assert.False(_connection.IsConnected);
        Assert.Equal(1, _connection.Disconnects);
        Assert.Equal(ConnectionState.Disconnected, runner.StateMachine.State);
    }

    [Fact]
    public async Task TemporaryConnectFailureWaitsOneSecondThenReconnects()
    {
        _connection.ThenConnect(FakeConnectOutcome.FailTemporarily);
        MeterRunner runner = CreateRunner();
        using CancellationTokenSource cancellation = new CancellationTokenSource();

        Task run = runner.RunAsync(cancellation.Token);

        // Just under the 1 second backoff: no second attempt yet.
        await MoveClockForwardAsync(TimeSpan.FromMilliseconds(999));
        Assert.Equal(1, _connection.ConnectAttempts);
        Assert.Equal(ConnectionState.Disconnected, runner.StateMachine.State);

        // Reach 1 second: it tries again and connects.
        _clock.Advance(TimeSpan.FromMilliseconds(1));
        await _connection.WaitForConnectAttemptsAsync(2);
        await Wait.UntilAsync(() => runner.StateMachine.State == ConnectionState.Connected, "the runner to reconnect");
        Assert.True(_connection.IsConnected);

        await StopRunnerAsync(run, cancellation);
    }

    [Fact]
    public async Task RepeatedFailuresWaitOneThenTwoThenFourSeconds()
    {
        _connection.ThenConnect(
            FakeConnectOutcome.FailTemporarily,
            FakeConnectOutcome.FailTemporarily,
            FakeConnectOutcome.FailTemporarily);
        MeterRunner runner = CreateRunner();
        using CancellationTokenSource cancellation = new CancellationTokenSource();

        Task run = runner.RunAsync(cancellation.Token);

        // After the 1st failure it waits 1 second.
        await MoveClockForwardAsync(TimeSpan.FromSeconds(1));
        await _connection.WaitForConnectAttemptsAsync(2);

        // After the 2nd failure it waits 2 seconds.
        await MoveClockForwardAsync(TimeSpan.FromSeconds(1.999));
        Assert.Equal(2, _connection.ConnectAttempts);
        _clock.Advance(TimeSpan.FromMilliseconds(1));
        await _connection.WaitForConnectAttemptsAsync(3);

        // After the 3rd failure it waits 4 seconds.
        await MoveClockForwardAsync(TimeSpan.FromSeconds(3.999));
        Assert.Equal(3, _connection.ConnectAttempts);
        _clock.Advance(TimeSpan.FromMilliseconds(1));
        await _connection.WaitForConnectAttemptsAsync(4);

        await Wait.UntilAsync(() => runner.StateMachine.State == ConnectionState.Connected, "the runner to connect");

        await StopRunnerAsync(run, cancellation);
    }

    [Fact]
    public async Task TimeoutIsRetriedAndLoggedAsAWarning()
    {
        _connection.ThenConnect(FakeConnectOutcome.TimeOut);
        MeterRunner runner = CreateRunner();
        using CancellationTokenSource cancellation = new CancellationTokenSource();

        Task run = runner.RunAsync(cancellation.Token);
        await MoveClockForwardAsync(TimeSpan.FromSeconds(1));
        await _connection.WaitForConnectAttemptsAsync(2);

        Assert.True(_logger.HasEntry(LogLevel.Warning, MeterFixtures.MeterId));

        await StopRunnerAsync(run, cancellation);
    }

    [Fact]
    public async Task PermanentRefusalStopsWithoutRetryingAndLogsAnError()
    {
        _connection.ThenConnect(FakeConnectOutcome.RefusePermanently);
        MeterRunner runner = CreateRunner();

        await Assert.ThrowsAsync<PermanentConnectionRefusedException>(() => runner.RunAsync());

        Assert.Equal(1, _connection.ConnectAttempts);
        Assert.Equal(0, _clock.PendingTimerCount);
        Assert.Equal(ConnectionState.Disconnected, runner.StateMachine.State);
        Assert.True(_logger.HasEntry(LogLevel.Error, MeterFixtures.MeterId));
    }

    [Fact]
    public async Task LosingTheConnectionWhileSendingReconnectsAndCarriesOn()
    {
        _connection.FailNextSend();
        MeterRunner runner = CreateRunner();
        using CancellationTokenSource cancellation = new CancellationTokenSource();

        Task run = runner.RunAsync(cancellation.Token);

        // The first reading fails to send, so the runner closes the connection.
        await MoveClockForwardAsync(TimeSpan.FromSeconds(15));
        await Wait.UntilAsync(() => _connection.Disconnects == 1, "the dropped connection to be closed");
        Assert.Empty(_connection.SentReadings);

        // It waits 1 second, reconnects, and the next reading gets through.
        await MoveClockForwardAsync(TimeSpan.FromSeconds(1));
        await _connection.WaitForConnectAttemptsAsync(2);
        await MoveClockForwardAsync(TimeSpan.FromSeconds(15));
        await _connection.WaitForReadingsAsync(1);
        Assert.Equal(ConnectionState.Connected, runner.StateMachine.State);

        await StopRunnerAsync(run, cancellation);
    }

    [Fact]
    public async Task RunnerCannotBeStartedTwiceAtTheSameTime()
    {
        MeterRunner runner = CreateRunner();
        using CancellationTokenSource cancellation = new CancellationTokenSource();

        Task run = runner.RunAsync(cancellation.Token);

        await Assert.ThrowsAsync<InvalidOperationException>(() => runner.RunAsync(cancellation.Token));

        await StopRunnerAsync(run, cancellation);
    }

    [Fact]
    public async Task TwelveMetersRunSideBySideOnOneClock()
    {
        List<string> meterIds = MeterFixtures.TwelveMeterIds();
        List<FakeMeterConnection> connections = new List<FakeMeterConnection>();
        List<Task> runs = new List<Task>();
        using CancellationTokenSource cancellation = new CancellationTokenSource();

        // Meter 1 sends after 15 seconds, meter 2 after 16, ... meter 12 after 26.
        for (int i = 0; i < meterIds.Count; i++)
        {
            FakeMeterConnection connection = new FakeMeterConnection();
            ReadingGenerator generator = ScriptedReadingGenerator.Create(_clock, new int[] { 15 + i });
            RetryPolicy retryPolicy = new RetryPolicy(new ScriptedRandom());
            MeterRunner runner = new MeterRunner(meterIds[i], connection, generator, retryPolicy, _clock, _logger);

            connections.Add(connection);
            runs.Add(runner.RunAsync(cancellation.Token));
        }

        await _clock.WaitForPendingTimersAsync(12);
        _clock.Advance(TimeSpan.FromSeconds(26));

        // Every meter has sent exactly one reading, with its own id on it.
        for (int i = 0; i < meterIds.Count; i++)
        {
            await connections[i].WaitForReadingsAsync(1);
            MeterReadingDraft reading = Assert.Single(connections[i].SentReadings);
            Assert.Equal(meterIds[i], reading.MeterId);
        }

        await cancellation.CancelAsync();
        foreach (Task run in runs)
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        }
    }

    [Fact]
    public async Task FakeCanSendABillBackAfterEachReading()
    {
        _connection.ReplyWithBillAfterEachReading = true;
        BillPayload? receivedBill = null;
        _connection.BillReceived += bill => receivedBill = bill;
        MeterRunner runner = CreateRunner();
        using CancellationTokenSource cancellation = new CancellationTokenSource();

        Task run = runner.RunAsync(cancellation.Token);
        await MoveClockForwardAsync(TimeSpan.FromSeconds(15));
        await Wait.UntilAsync(() => receivedBill != null, "a bill to be sent back");

        Assert.NotNull(receivedBill);
        Assert.Equal(MeterFixtures.MeterId, receivedBill.MeterId);
        decimal expectedClosing = Math.Round((decimal)_connection.SentReadings[0].ReadingValue, 3);
        Assert.Equal(expectedClosing, receivedBill.ClosingRegisterKwh);

        await StopRunnerAsync(run, cancellation);
    }
}
