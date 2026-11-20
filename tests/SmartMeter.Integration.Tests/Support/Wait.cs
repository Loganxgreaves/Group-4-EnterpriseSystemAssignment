namespace SmartMeter.Integration.Tests.Support;

// Helper for waiting on something that happens on another thread or over the network.
// It checks every 20 milliseconds and gives up after 5 seconds,
// so a broken test fails instead of hanging forever.
public static class Wait
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    public static async Task UntilAsync(Func<bool> condition, string description)
    {
        DateTime giveUpAt = DateTime.UtcNow + DefaultTimeout;

        while (condition() == false)
        {
            if (DateTime.UtcNow > giveUpAt)
            {
                throw new TimeoutException("Gave up waiting for: " + description);
            }

            await Task.Delay(20);
        }
    }
}
