namespace SmartMeter.Client.Core.Generation;

//represents one smart meter readin
public class MeterReadingDraft
{
    public string MeterId { get; set; }
    public DateTime Timestamp { get; set; }
    public double ReadingValue { get; set; }
    public int PowerWatts { get; set; }
}