namespace SmartMeter.Client.Core.Generation;


/// Represents one simulated reading before it is converted into the MQTT wire payload.

public class MeterReadingDraft
{
    public string MeterId { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public double ReadingValue { get; set; }
    public int PowerWatts { get; set; }
}