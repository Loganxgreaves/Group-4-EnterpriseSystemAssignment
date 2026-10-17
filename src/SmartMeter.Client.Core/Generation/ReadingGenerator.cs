namespace SmartMeter.Client.Core.Generation;

public class ReadingGenerator
{
    private readonly Random _random = new();
    private double _currentReading = 1000.0; // Starting reading value

    public MeterReadingDraft GenerateReading(string meterId)
    {
        int powerWatts = _random.Next(150, 901); // Random power consumption
        double increment = powerWatts / 3600000.0;
        _currentReading += increment;

        return new MeterReadingDraft
        {
            MeterId = meterId,
            Timestamp = DateTime.UtcNow,
            ReadingValue = _currentReading,
            PowerWatts = powerWatts
        };
    }

    public int GetNextIntervalSeconds()
    {
        return _random.Next(15, 60); // Random interval between 15 and 60 seconds
    }
}