using Microsoft.Extensions.Logging;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;
using SmartMeter.Server.Domain;
using SmartMeter.Server.Storage;

namespace SmartMeter.Server.Messaging;
//Pretty self-explanatory should handle meter reading
public sealed class MeterReadingHandler(IMeterPublisher publisher,
    IBillingService billing,
    IMeterRepository meters,
    IMeterReadingRepository readings,
    IReadingOutcomeRepository outcomes,
    ILogger<MeterReadingHandler> logger) : IInboundHandler
{
    private readonly IMeterPublisher _publisher = publisher;
    private readonly IBillingService _billing = billing;
    private readonly IMeterRepository _meters = meters;
    private readonly IMeterReadingRepository _readings = readings;
    private readonly IReadingOutcomeRepository _outcomes = outcomes;
    private readonly ILogger<MeterReadingHandler> _logger = logger;
    public MeterTopicKind Kind { get; } = MeterTopicKind.Reading;

    //This method tries to read the meter from the mqtt publish and then create a bill from that reading based
    //on the previous reading from there it converts the bill to a dto and then publishes it back to mqtt
    public async Task HandleAsync(TopicContext context, string payload, CancellationToken ct)
    {
        if (!MeterJson.TryDeserialize<ReadingSubmit>(payload, out var submit) || submit is null)
        {
            _logger.LogWarning("Meter {MeterId} sent a reading that could not be read",
                context.MeterId);
            await _publisher.PublishErrorAsync(
                context.MeterId,
                new ErrorPayload{Code = ErrorCodes.MalformedMessage, Message = "The reading could not be read"},
                ct);
            return;
        }

        var reading = new MeterReading(
            context.MeterId,
            submit.Sequence,
            submit.RegisterKwh,
            submit.InstantaneousWatts,
            submit.ReadAtUtc);

        var meter = await _meters.GetByIdAsync(context.MeterId, ct);
        if (meter is null)
        {
            await _publisher.PublishErrorAsync(
                context.MeterId,
                new ErrorPayload { Code = ErrorCodes.NotAuthorized, Message = "The meter is not registered" },
                ct);
            return;
        }
        var storedReadings = await _readings.GetByMeterAsync(context.MeterId, ct);

        // A meter that retries after a lost acknowledgement must not be billed twice.
        if (storedReadings.Any(stored => stored.Sequence == reading.Sequence))
        {
            var existingBill = await _outcomes.GetLatestBillAsync(context.MeterId, ct);
            if (existingBill is not null)
            {
                await _publisher.PublishBillAsync(
                    context.MeterId,
                    BillPayloadMapper.ToBillPayload(existingBill),
                    ct);
            }

            return;
        }

        if (storedReadings.Count == 0)
        {
            await _readings.SaveAsync(reading, ct);
            await _outcomes.SaveAsync(new ReadingOutcome()
            {
                MeterId = context.MeterId,
                Sequence = submit.Sequence,
                Accepted = true,
                Bill = null
            }, ct);
            return;
        }

        var bill = _billing.CreateBill(meter, storedReadings[^1], reading);
        await  _readings.SaveAsync(reading, ct);
        await _outcomes.SaveAsync(new ReadingOutcome
        {
            MeterId = context.MeterId,
            Sequence = submit.Sequence,
            Accepted = true,
            Bill = bill,
        }, ct);
        await _publisher.PublishBillAsync(context.MeterId, BillPayloadMapper.ToBillPayload(bill), ct);
        _logger.LogInformation("Published bill for {MeterId} sequence {Sequence}: {AmountDue}p due.",
            context.MeterId, submit.Sequence, bill.AmountDue);
    }
}
