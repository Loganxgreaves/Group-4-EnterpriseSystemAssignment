namespace SmartMeter.Client.Core.Generation;

using System.Runtime.CompilerServices;


/// Simulates meter demand and kWh readings using randomized intervals and watt values.

public class ReadingGenerator
{
    private readonly Random _random;
    private readonly TimeProvider _timeProvider;
    private double _currentReading = 1000.0; // Starting reading value

    public ReadingGenerator(Random? random = null, TimeProvider? timeProvider = null)
    {
        _random = random ?? new Random();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public MeterReadingDraft GenerateReading(string meterId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(meterId);
        return GenerateReading(meterId, 1);
    }

    public async IAsyncEnumerable<MeterReadingDraft> GenerateReadingsAsync(
        string meterId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(meterId);

        while (true)
        {
            var intervalSeconds = GetNextIntervalSeconds();
            await Task.Delay(
                TimeSpan.FromSeconds(intervalSeconds),
                _timeProvider,
                cancellationToken);

            yield return GenerateReading(meterId, intervalSeconds);
        }
    }

    private MeterReadingDraft GenerateReading(string meterId, int elapsedSeconds)
    {
        int powerWatts = _random.Next(150, 901); // 150–900 W
        double increment = powerWatts * elapsedSeconds / 3_600_000.0;
        _currentReading += increment;

        return new MeterReadingDraft
        {
            MeterId = meterId,
            Timestamp = _timeProvider.GetUtcNow().UtcDateTime,
            ReadingValue = _currentReading,
            PowerWatts = powerWatts
        };
    }

    public int GetNextIntervalSeconds()
    {
        return _random.Next(15, 61); // Random interval between 15 and 60 seconds
    }
}