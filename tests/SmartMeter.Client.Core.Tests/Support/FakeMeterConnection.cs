using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Transport;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.Tests.Support;

// What the fake should do when someone tries to connect.
public enum FakeConnectOutcome
{
    Succeed,
    FailTemporarily,
    TimeOut,
    RefusePermanently,
}

// A pretend connection to the server. It never touches the network.
// Tests tell it how to behave and then check what was sent to it.
public sealed class FakeMeterConnection : IMeterConnection
{
    // The runner and the test use this object from different threads,
    // so every change to the fields below happens inside a lock.
    private readonly object _lock = new object();

    private readonly Queue<FakeConnectOutcome> _plannedOutcomes = new Queue<FakeConnectOutcome>();
    private readonly List<MeterReadingDraft> _sentReadings = new List<MeterReadingDraft>();
    private int _sendsToFail;
    private int _connectAttempts;
    private int _disconnects;
    private bool _isConnected;

    public event Action<BillPayload>? BillReceived;
    public event Action<GridAlertPayload>? GridAlertReceived;

    // Used once the planned outcomes have run out.
    public FakeConnectOutcome DefaultConnectOutcome { get; set; } = FakeConnectOutcome.Succeed;

    // When true, the fake sends a bill back after every reading, like the real server will.
    public bool ReplyWithBillAfterEachReading { get; set; }

    public int ConnectAttempts
    {
        get { lock (_lock) { return _connectAttempts; } }
    }

    public int Disconnects
    {
        get { lock (_lock) { return _disconnects; } }
    }

    public bool IsConnected
    {
        get { lock (_lock) { return _isConnected; } }
    }

    // Returns a copy, so the test can read it safely while the runner keeps sending.
    public List<MeterReadingDraft> SentReadings
    {
        get { lock (_lock) { return new List<MeterReadingDraft>(_sentReadings); } }
    }

    // Plan what the next connect attempts should do, in order.
    public FakeMeterConnection ThenConnect(params FakeConnectOutcome[] outcomes)
    {
        lock (_lock)
        {
            foreach (FakeConnectOutcome outcome in outcomes)
            {
                _plannedOutcomes.Enqueue(outcome);
            }
        }

        return this;
    }

    // Make the next reading fail as if the connection dropped.
    public FakeMeterConnection FailNextSend()
    {
        lock (_lock)
        {
            _sendsToFail = _sendsToFail + 1;
        }

        return this;
    }

    public void PushBill(BillPayload bill)
    {
        BillReceived?.Invoke(bill);
    }

    public void PushGridAlert(GridAlertPayload alert)
    {
        GridAlertReceived?.Invoke(alert);
    }

    public Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        FakeConnectOutcome outcome;
        lock (_lock)
        {
            _connectAttempts = _connectAttempts + 1;

            if (_plannedOutcomes.Count > 0)
            {
                outcome = _plannedOutcomes.Dequeue();
            }
            else
            {
                outcome = DefaultConnectOutcome;
            }

            if (outcome == FakeConnectOutcome.Succeed)
            {
                _isConnected = true;
            }
        }

        if (outcome == FakeConnectOutcome.FailTemporarily)
        {
            throw new TemporaryTransportException("Fake connection failed.", new IOException("Fake network error."));
        }

        if (outcome == FakeConnectOutcome.TimeOut)
        {
            throw new TemporaryTransportException("Fake connection timed out.", new TimeoutException("Fake timeout."));
        }

        if (outcome == FakeConnectOutcome.RefusePermanently)
        {
            throw new PermanentConnectionRefusedException("Fake server refused the login.");
        }

        return Task.CompletedTask;
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            _disconnects = _disconnects + 1;
            _isConnected = false;
        }

        return Task.CompletedTask;
    }

    public Task SendReadingAsync(MeterReadingDraft reading, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reading);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            if (_isConnected == false)
            {
                throw new InvalidOperationException("A reading was sent while the fake connection was not connected.");
            }

            if (_sendsToFail > 0)
            {
                _sendsToFail = _sendsToFail - 1;
                _isConnected = false;
                throw new TemporaryTransportException("Fake connection dropped while sending.", new IOException("Fake network error."));
            }

            _sentReadings.Add(reading);
        }

        if (ReplyWithBillAfterEachReading)
        {
            PushBill(BillFixtures.ForReading(reading));
        }

        return Task.CompletedTask;
    }

    public Task WaitForReadingsAsync(int count)
    {
        return Wait.UntilAsync(() => SentReadings.Count >= count, count + " reading(s) to be sent");
    }

    public Task WaitForConnectAttemptsAsync(int count)
    {
        return Wait.UntilAsync(() => ConnectAttempts >= count, count + " connect attempt(s)");
    }
}
