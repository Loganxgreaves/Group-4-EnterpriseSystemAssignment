namespace SmartMeter.Client.Core.Tests.Support;

// A pretend clock. Time only moves forward when a test calls Advance,
// so a test can "wait" 60 seconds without actually waiting.
// Anything that uses Task.Delay with this clock finishes when the clock reaches its time.
public sealed class TestTimeProvider : TimeProvider
{
    public static readonly DateTimeOffset DefaultStart = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly object _lock = new object();
    private readonly List<FakeTimer> _timers = new List<FakeTimer>();
    private DateTimeOffset _now;

    public TestTimeProvider()
    {
        _now = DefaultStart;
    }

    public override TimeZoneInfo LocalTimeZone
    {
        get { return TimeZoneInfo.Utc; }
    }

    public override long TimestampFrequency
    {
        get { return TimeSpan.TicksPerSecond; }
    }

    // How many timers are still waiting to go off.
    public int PendingTimerCount
    {
        get
        {
            lock (_lock)
            {
                int count = 0;
                foreach (FakeTimer timer in _timers)
                {
                    if (timer.DueAt != null)
                    {
                        count = count + 1;
                    }
                }

                return count;
            }
        }
    }

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            return _now;
        }
    }

    public override long GetTimestamp()
    {
        return GetUtcNow().UtcTicks;
    }

    // Task.Delay calls this to ask for a timer.
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        FakeTimer timer = new FakeTimer(this, callback, state);
        lock (_lock)
        {
            timer.Schedule(_now, dueTime, period);
            _timers.Add(timer);
        }

        return timer;
    }

    // Move the clock forward, setting off any timers that become due on the way, earliest first.
    public void Advance(TimeSpan amount)
    {
        DateTimeOffset target;
        lock (_lock)
        {
            target = _now + amount;
        }

        while (true)
        {
            FakeTimer? nextTimer = null;
            lock (_lock)
            {
                foreach (FakeTimer timer in _timers)
                {
                    bool isDue = timer.DueAt != null && timer.DueAt <= target;
                    bool isEarlier = nextTimer == null || timer.DueAt < nextTimer.DueAt;
                    if (isDue && isEarlier)
                    {
                        nextTimer = timer;
                    }
                }

                if (nextTimer == null)
                {
                    _now = target;
                    return;
                }

                _now = nextTimer.DueAt!.Value;
                nextTimer.MarkAsFired(_now);
            }

            // Run the timer outside the lock, because it may create new timers.
            nextTimer.Fire();
        }
    }

    // Waits until the code under test has started waiting on the clock.
    public Task WaitForPendingTimersAsync(int count = 1)
    {
        return Wait.UntilAsync(() => PendingTimerCount >= count, count + " pending timer(s)");
    }

    private void RemoveTimer(FakeTimer timer)
    {
        lock (_lock)
        {
            _timers.Remove(timer);
        }
    }

    private void RescheduleTimer(FakeTimer timer, TimeSpan dueTime, TimeSpan period)
    {
        lock (_lock)
        {
            timer.Schedule(_now, dueTime, period);
        }
    }

    private sealed class FakeTimer : ITimer
    {
        private readonly TestTimeProvider _clock;
        private readonly TimerCallback _callback;
        private readonly object? _state;
        private TimeSpan _period = Timeout.InfiniteTimeSpan;

        public FakeTimer(TestTimeProvider clock, TimerCallback callback, object? state)
        {
            _clock = clock;
            _callback = callback;
            _state = state;
        }

        // When this timer should go off, or null if it is not waiting.
        public DateTimeOffset? DueAt { get; private set; }

        public void Schedule(DateTimeOffset now, TimeSpan dueTime, TimeSpan period)
        {
            _period = period;

            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                DueAt = null;
            }
            else
            {
                DueAt = now + dueTime;
            }
        }

        public void MarkAsFired(DateTimeOffset now)
        {
            bool repeats = _period != Timeout.InfiniteTimeSpan && _period > TimeSpan.Zero;

            if (repeats)
            {
                DueAt = now + _period;
            }
            else
            {
                DueAt = null;
            }
        }

        public void Fire()
        {
            _callback(_state);
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            _clock.RescheduleTimer(this, dueTime, period);
            return true;
        }

        public void Dispose()
        {
            _clock.RemoveTimer(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
