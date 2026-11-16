using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Runtime;
using SmartMeter.Client.Core.Transport;
using Xunit;

namespace SmartMeter.Client.Core.Tests.Generation;

public class ReadingGeneratorTests
{
    [Fact]
    public void GeneratedReadingsHavePlausiblePowerAndIncreasingRegister()
    {
        var generator = new ReadingGenerator(new Random(42));
        var previousReading = 1000.0;

        for (var index = 0; index < 100; index++)
        {
            var reading = generator.GenerateReading("meter-1");

            Assert.InRange(reading.PowerWatts, 150, 900);
            Assert.True(reading.ReadingValue > previousReading);
            previousReading = reading.ReadingValue;
        }
    }

    [Fact]
    public void GeneratedIntervalsAreBetweenFifteenAndSixtySeconds()
    {
        var generator = new ReadingGenerator(new Random(42));

        for (var index = 0; index < 100; index++)
        {
            Assert.InRange(generator.GetNextIntervalSeconds(), 15, 60);
        }
    }

    [Fact]
    public async Task ReadingStreamEmitsAfterTimerAndRegisterKeepsIncreasing()
    {
        var timeProvider = new ManualTimeProvider();
        var generator = new ReadingGenerator(new Random(42), timeProvider);
        await using var readings = generator.GenerateReadingsAsync("meter-1").GetAsyncEnumerator();

        var firstMove = readings.MoveNextAsync().AsTask();
        await timeProvider.WaitForTimerAsync();
        timeProvider.Advance(TimeSpan.FromSeconds(60));

        Assert.True(await firstMove);
        var firstReading = readings.Current;
        Assert.Equal("meter-1", firstReading.MeterId);
        Assert.InRange(firstReading.PowerWatts, 150, 900);
        Assert.Equal(timeProvider.GetUtcNow().UtcDateTime, firstReading.Timestamp);
        Assert.True(firstReading.ReadingValue > 1000.0);

        var secondMove = readings.MoveNextAsync().AsTask();
        await timeProvider.WaitForTimerAsync();
        timeProvider.Advance(TimeSpan.FromSeconds(60));

        Assert.True(await secondMove);
        Assert.True(readings.Current.ReadingValue > firstReading.ReadingValue);
    }

    [Fact]
    public async Task MeterRunnerSendsGeneratedReadingsThroughConnectionInterface()
    {
        var timeProvider = new ManualTimeProvider();
        var connection = new RecordingMeterConnection();
        var runner = new MeterRunner(
            "meter-1",
            connection,
            new ReadingGenerator(new Random(42), timeProvider));
        using var cancellation = new CancellationTokenSource();

        var runTask = runner.RunAsync(cancellation.Token);
        await timeProvider.WaitForTimerAsync();
        timeProvider.Advance(TimeSpan.FromSeconds(60));
        var sentReading = await connection.WaitForReadingAsync();

        Assert.True(connection.IsConnected);
        Assert.Equal("meter-1", sentReading.MeterId);
        Assert.InRange(sentReading.PowerWatts, 150, 900);

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runTask);
        Assert.False(connection.IsConnected);
        Assert.Equal(1, connection.ConnectCount);
        Assert.Equal(1, connection.DisconnectCount);
    }

    private sealed class RecordingMeterConnection : IMeterConnection
    {
        private readonly TaskCompletionSource<MeterReadingDraft> _readingReceived =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsConnected { get; private set; }
        public int ConnectCount { get; private set; }
        public int DisconnectCount { get; private set; }

        public event Action<SmartMeter.Contracts.Messages.BillPayload>? BillReceived
        {
            add { }
            remove { }
        }
        public event Action<SmartMeter.Contracts.Messages.GridAlertPayload>? GridAlertReceived
        {
            add { }
            remove { }
        }

        public Task ConnectAsync(CancellationToken cancellationToken = default)
        {
            IsConnected = true;
            ConnectCount++;
            return Task.CompletedTask;
        }

        public Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            IsConnected = false;
            DisconnectCount++;
            return Task.CompletedTask;
        }

        public Task SendReadingAsync(
            MeterReadingDraft reading,
            CancellationToken cancellationToken = default)
        {
            _readingReceived.TrySetResult(reading);
            return Task.CompletedTask;
        }

        public Task<MeterReadingDraft> WaitForReadingAsync() =>
            _readingReceived.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private readonly List<ManualTimer> _timers = [];
        private readonly TaskCompletionSource _timerCreated =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private DateTimeOffset _utcNow = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            var timer = new ManualTimer(callback, state, dueTime);
            _timers.Add(timer);
            _timerCreated.TrySetResult();
            return timer;
        }

        public Task WaitForTimerAsync() => _timerCreated.Task.WaitAsync(TimeSpan.FromSeconds(5));

        public void Advance(TimeSpan elapsed)
        {
            _utcNow += elapsed;
            foreach (var timer in _timers.ToArray())
            {
                timer.Advance(elapsed);
            }
        }

        private sealed class ManualTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime) : ITimer
        {
            private TimeSpan _remaining = dueTime;
            private bool _disposed;

            public bool Change(TimeSpan newDueTime, TimeSpan period)
            {
                _remaining = newDueTime;
                _disposed = false;
                return true;
            }

            public void Advance(TimeSpan elapsed)
            {
                if (_disposed)
                {
                    return;
                }

                if (_remaining > elapsed)
                {
                    _remaining -= elapsed;
                    return;
                }

                _disposed = true;
                callback(state);
            }

            public void Dispose() => _disposed = true;

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
