using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Resilience;
using SmartMeter.Client.Core.Transport;
using Microsoft.Extensions.Logging;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.Runtime;

/// <summary>
/// Coordinates one meter's complete session: connect, generate readings, publish them,
/// receive server events, and recover through the connection retry policy.
/// </summary>
public sealed class MeterRunner : IMeterRunner
{
    private readonly string _meterId;
    private readonly IMeterConnection _connection;
    private readonly ReadingGenerator _readingGenerator;
    private readonly RetryPolicy _retryPolicy;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<MeterRunner>? _logger;
    private int _isRunning;

    public MeterRunner(
        string meterId,
        IMeterConnection connection,
        ReadingGenerator? readingGenerator = null,
        RetryPolicy? retryPolicy = null,
        TimeProvider? timeProvider = null,
        ILogger<MeterRunner>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(meterId);
        ArgumentNullException.ThrowIfNull(connection);

        _meterId = meterId;
        _connection = connection;
        _readingGenerator = readingGenerator ?? new ReadingGenerator();
        _retryPolicy = retryPolicy ?? new RetryPolicy();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
        _connection.BillReceived += OnBillReceived;
        _connection.GridAlertReceived += OnGridAlertReceived;
    }

    public ConnectionStateMachine StateMachine { get; } = new();

    public event Action<ConnectionState>? StateChanged;
    public event Action<BillPayload>? BillReceived;
    public event Action<GridAlertPayload>? GridAlertReceived;
    public event Action<string>? ErrorOccurred;
    public event Action<MeterReadingDraft>? ReadingSubmitted;

    public string MeterId => _meterId;
    public ConnectionState State => StateMachine.State;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        // Session section: connect once, generate readings continuously, and recover with retry backoff.
        if (Interlocked.CompareExchange(ref _isRunning, 1, 0) != 0)
        {
            throw new InvalidOperationException("This meter runner is already running.");
        }

        var attemptNumber = 0;
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var connected = false;
                try
                {
                    Transition(StateMachine.StartConnecting);
                    await _connection.ConnectAsync(cancellationToken);
                    connected = true;
                    Transition(StateMachine.ConnectionSucceeded);

                    await foreach (var reading in _readingGenerator.GenerateReadingsAsync(_meterId, cancellationToken))
                    {
                        await _connection.SendReadingAsync(reading, cancellationToken);
                        ReadingSubmitted?.Invoke(reading);
                        attemptNumber = 0;
                    }

                    return;
                }
                catch (PermanentConnectionRefusedException)
                {
                    const string message = "The broker permanently refused meter";
                    ErrorOccurred?.Invoke($"The broker permanently refused meter '{_meterId}'. Check the meter credentials.");
                    if (_logger is null)
                    {
                        Console.Error.WriteLine($"{message} '{_meterId}'; the client will not retry.");
                    }
                    else
                    {
                        _logger.LogError("{Message} {MeterId}; the client will not retry.", message, _meterId);
                    }

                    throw;
                }
                catch (TemporaryTransportException exception)
                {
                    ErrorOccurred?.Invoke(exception.Message);
                    if (_logger is null)
                    {
                        Console.Error.WriteLine(
                            $"Temporary connection problem for meter '{_meterId}': {exception.Message} " +
                            $"Retry attempt {attemptNumber + 1} will use backoff.");
                    }
                    else
                    {
                        _logger.LogWarning(
                            exception,
                            "Temporary connection problem for meter {MeterId}; retry attempt {AttemptNumber} will use backoff.",
                            _meterId,
                            attemptNumber + 1);
                    }

                    if (StateMachine.State == ConnectionState.Connecting)
                    {
                        Transition(StateMachine.ConnectionFailed);
                    }
                    else if (StateMachine.State == ConnectionState.Connected)
                    {
                        Transition(StateMachine.ConnectionDegraded);
                        Transition(StateMachine.ConnectionFailed);
                    }
                }
                finally
                {
                    try
                    {
                        if (connected)
                        {
                            await _connection.DisconnectAsync(cancellationToken);
                        }
                    }
                    finally
                    {
                        if (StateMachine.State != ConnectionState.Disconnected)
                        {
                            Transition(StateMachine.ConnectionDisconnected);
                        }
                    }
                }

                await Task.Delay(
                    _retryPolicy.GetDelay(attemptNumber),
                    _timeProvider,
                    cancellationToken);
                attemptNumber = Math.Min(attemptNumber + 1, 39);
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            Volatile.Write(ref _isRunning, 0);
        }
    }

    private void Transition(Action transition)
    {
        transition();
        StateChanged?.Invoke(StateMachine.State);
    }

    private void OnBillReceived(BillPayload bill)
    {
        BillReceived?.Invoke(bill);
    }

    private void OnGridAlertReceived(GridAlertPayload alert)
    {
        GridAlertReceived?.Invoke(alert);
    }
}
