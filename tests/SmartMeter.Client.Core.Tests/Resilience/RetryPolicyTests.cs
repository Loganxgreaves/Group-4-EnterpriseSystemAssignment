using SmartMeter.Client.Core.Resilience;
using Xunit;

namespace SmartMeter.Client.Core.Tests.Resilience;

public class RetryPolicyTests
{
    [Fact]
    public void DelayGrowsExponentiallyAndIncludesJitter()
    {
        var retryPolicy = new RetryPolicy(new Random(42));
        var previousDelay = TimeSpan.Zero;
        var observedJitters = new HashSet<double>();

        for (var attempt = 0; attempt <= 39; attempt++)
        {
            var delay = retryPolicy.GetDelay(attempt);
            var baseDelaySeconds = Math.Pow(2, attempt);

            Assert.True(delay > previousDelay);
            Assert.True(delay.TotalSeconds >= baseDelaySeconds);
            Assert.True(delay.TotalSeconds < baseDelaySeconds + 1);
            if (attempt <= 10)
            {
                Assert.True(delay.TotalSeconds > baseDelaySeconds);
                observedJitters.Add(delay.TotalSeconds - baseDelaySeconds);
            }

            previousDelay = delay;
        }

        Assert.True(observedJitters.Count > 1);
    }

    [Fact]
    public void SeededRandomProducesRepeatableDelays()
    {
        var firstPolicy = new RetryPolicy(new Random(123));
        var secondPolicy = new RetryPolicy(new Random(123));

        for (var attempt = 0; attempt < 10; attempt++)
        {
            Assert.Equal(firstPolicy.GetDelay(attempt), secondPolicy.GetDelay(attempt));
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(40)]
    public void RejectsUnsupportedAttemptNumbers(int attemptNumber)
    {
        var retryPolicy = new RetryPolicy(new Random(123));

        Assert.Throws<ArgumentOutOfRangeException>(() => retryPolicy.GetDelay(attemptNumber));
    }
}
