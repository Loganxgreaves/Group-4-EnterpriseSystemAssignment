using Microsoft.Extensions.Logging;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using SmartMeter.Server.Storage;

namespace SmartMeter.Server.Messaging;

public sealed class BillGetHandler(
    IReadingOutcomeRepository outcomes,
    ILogger<BillGetHandler> logger,
    IMeterPublisher meterPublisher)
    : IInboundHandler
{
    private readonly ILogger<BillGetHandler> _logger = logger;
    private readonly IMeterPublisher _meterPublisher = meterPublisher;
    private readonly IReadingOutcomeRepository _outcomes = outcomes;

    public MeterTopicKind Kind => MeterTopicKind.BillRequest;

    public async Task HandleAsync(TopicContext context, string payload, CancellationToken ct = default)
    {
        if (!MeterJson.TryDeserialize<BillGet>(payload, out _))
        {
            _logger.LogWarning("Meter {MeterId} sent a bill request that could not be read", context.MeterId);
            await _meterPublisher.PublishErrorAsync(
                context.MeterId,
                new ErrorPayload { Code = ErrorCodes.MalformedMessage, Message = "The bill request cannot be read" },
                ct);
            return;
        }

        var latestBill = await _outcomes.GetLatestBillAsync(context.MeterId, ct);
        if (latestBill is null)
        {
            //Only publish if there actually is a bill
            _logger.LogInformation("Cannot find latest bill for meter {MeterId}", context.MeterId);
            return;
        }

        await _meterPublisher.PublishBillAsync(context.MeterId, BillPayloadMapper.ToBillPayload(latestBill), ct);
    }
}
