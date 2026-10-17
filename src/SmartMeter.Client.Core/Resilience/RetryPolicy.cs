namespace SmartMeter.Client.Core.Runtime;
// Decides how long to wait before retrying a failed operation
public class RetryPolicy
{
    // random value used for "small random wobble" - jitter
    private readonly Random _random = new();

    //returns the delay for a retry attempt
    public TimeSpan GetDelay(int attemptNumber)
    {
        var baseDelay = Math.Pow(2, attemptNumber);
        var jitter = _random.NextDouble();
        return TimeSpan.FromSeconds(baseDelay + jitter);
    }
}