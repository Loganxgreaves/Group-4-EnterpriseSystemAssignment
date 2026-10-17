using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Transport;

namespace SmartMeter.Client.Core.Runtime;

public sealed class MeterRunner
{
    private readonly string _meterId;
    private readonly IMeterConnection _connection;
    private readonly ReadingGenerator _readingGenerator;
    private int _isRunning;

    public MeterRunner(
        string meterId,
        IMeterConnection connection,
        ReadingGenerator? readingGenerator = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(meterId);
        ArgumentNullException.ThrowIfNull(connection);

        _meterId = meterId;
        _connection = connection;
        _readingGenerator = readingGenerator ?? new ReadingGenerator();
    }

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.CompareExchange(ref _isRunning, 1, 0) != 0)
        {
            throw new InvalidOperationException("This meter runner is already running.");
        }

        var connected = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            await _connection.ConnectAsync();
            connected = true;

            await foreach (var reading in _readingGenerator.GenerateReadingsAsync(_meterId, cancellationToken))
            {
                await _connection.SendReadingAsync(reading);
            }
        }
        finally
        {
            try
            {
                if (connected)
                {
                    await _connection.DisconnectAsync();
                }
            }
            finally
            {
                Volatile.Write(ref _isRunning, 0);
            }
        }
    }
}
