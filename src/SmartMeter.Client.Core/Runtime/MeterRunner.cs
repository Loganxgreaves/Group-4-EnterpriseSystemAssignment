using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Resilience;
using SmartMeter.Client.Core.Transport;
using Microsoft.Extensions.Logging;

namespace SmartMeter.Client.Core.Runtime;

public sealed class MeterRunner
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
    }

    public ConnectionStateMachine StateMachine { get; } = new();

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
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
                    StateMachine.StartConnecting();
                    await _connection.ConnectAsync(cancellationToken);
                    connected = true;
                    StateMachine.ConnectionSucceeded();

                    await foreach (var reading in _readingGenerator.GenerateReadingsAsync(_meterId, cancellationToken))
                    {
                        await _connection.SendReadingAsync(reading, cancellationToken);
                        attemptNumber = 0;
                    }

                    return;
                }
                catch (PermanentConnectionRefusedException)
                {
                    const string message = "The broker permanently refused meter";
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
                        StateMachine.ConnectionFailed();
                    }
                    else if (StateMachine.State == ConnectionState.Connected)
                    {
                        StateMachine.ConnectionDegraded();
                        StateMachine.ConnectionFailed();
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
                            StateMachine.ConnectionDisconnected();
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
}
