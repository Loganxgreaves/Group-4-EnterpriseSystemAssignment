using Microsoft.Extensions.Logging;

namespace SmartMeter.Server.Messaging;

public sealed class MeterStatusHandler(
    ILogger<MeterStatusHandler> logger): IInboundHandler
{
    private readonly ILogger<MeterStatusHandler> _logger = logger;

    public MeterTopicKind Kind => MeterTopicKind.Status;
    public Task HandleAsync(TopicContext context, string payload, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Meter {MeterId} reported status: {StatusPayload}",
            context.MeterId,
            payload);
        return Task.CompletedTask;
    }
}
