using SmartMeter.Contracts.Messages;

namespace SmartMeter.Server.Messaging;

/// <summary>
/// the only place that knows a meter's bill or an error goes on a topic
/// Handlers depend on this rather than on the broker so they can be tested without one
/// </summary>
public interface IMeterPublisher
{
    Task PublishBillAsync(string meterId, BillPayload bill, CancellationToken cancellationToken = default);

    Task PublishErrorAsync(string meterId, ErrorPayload error, CancellationToken cancellationToken = default);

    Task PublishGridAlertAsync(GridAlertPayload alert, CancellationToken cancellationToken = default);

    /// <summary>Convenience overload </summary>
    Task PublishErrorAsync(
        string meterId,
        string code,
        string message,
        CancellationToken cancellationToken = default) =>
        PublishErrorAsync(
            meterId,
            new ErrorPayload { Code = code, Message = message },
            cancellationToken);
}
