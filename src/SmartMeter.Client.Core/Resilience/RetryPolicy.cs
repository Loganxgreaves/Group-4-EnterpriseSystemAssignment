namespace SmartMeter.Client.Core.Resilience;


/// Produces bounded delays with jitter for temporary connection failures.

public class RetryPolicy
{
    private const int MaximumAttemptNumber = 39;
    private readonly Random _random;

    public RetryPolicy(Random? random = null)
    {
        _random = random ?? new Random();
    }

    public TimeSpan GetDelay(int attemptNumber)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(attemptNumber);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(attemptNumber, MaximumAttemptNumber);

        var baseDelay = Math.Pow(2, attemptNumber);
        var jitter = _random.NextDouble();
        return TimeSpan.FromSeconds(baseDelay + jitter);
    }
}