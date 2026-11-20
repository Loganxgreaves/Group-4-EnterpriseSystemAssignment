using Microsoft.Extensions.Logging;
using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Resilience;
using SmartMeter.Client.Core.Transport;

namespace SmartMeter.Client.Core.Runtime;

/// <summary>
/// Creates a meter runner with default or explicitly supplied runtime dependencies.
/// </summary>
public static class MeterRunnerFactory
{
    public static MeterRunner Create(
        string meterId,
        IMeterConnection connection,
        ReadingGenerator? readingGenerator = null,
        RetryPolicy? retryPolicy = null,
        TimeProvider? timeProvider = null,
        ILogger<MeterRunner>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(meterId);
        ArgumentNullException.ThrowIfNull(connection);

        return new MeterRunner(
            meterId,
            connection,
            readingGenerator,
            retryPolicy,
            timeProvider,
            logger);
    }
}
