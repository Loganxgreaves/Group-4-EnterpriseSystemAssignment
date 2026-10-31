using Microsoft.Extensions.Logging;
using SmartMeter.Contracts;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Server.Messaging;

/// <summary>
/// Turns one inbound publication into a call on the handler that owns its topic kind.
/// </summary>
public sealed class TopicRouter
{
    private readonly IReadOnlyDictionary<MeterTopicKind, IInboundHandler> _handlers;
    private readonly IMeterPublisher _publisher;
    private readonly ILogger<TopicRouter> _logger;

    public TopicRouter(IEnumerable<IInboundHandler> handlers, IMeterPublisher publisher, ILogger<TopicRouter> logger)
    {
        ArgumentNullException.ThrowIfNull(handlers);
        _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        var byKind = new Dictionary<MeterTopicKind, IInboundHandler>();
        foreach (var handler in handlers)
        {
            if (!byKind.TryAdd(handler.Kind, handler))
            {
                throw new ArgumentException(
                    $"More than one handler is registered for '{handler.Kind}' messages.",
                    nameof(handlers));
            }
        }

        _handlers = byKind;
    }

    public bool CanRoute(MeterTopicKind kind) => _handlers.ContainsKey(kind);

    /// <summary>
    /// Routes one publication from the client.
    /// </summary>
    public async Task RouteAsync(
        string clientId,
        string topic,
        string payload,
        CancellationToken cancellationToken = default)
    {
        if (!TopicContext.TryParse(topic, out var context) || context is null)
        {
            _logger.LogWarning(
                "Client {ClientId} published to {Topic}, which is not a topic a meter may publish to. Dropping the message.",
                clientId,
                topic);

            await TryPublishErrorAsync(
                clientId,
                ErrorCodes.UnknownTopic,
                $"Topic '{topic}' is not a topic a meter may publish to.",
                cancellationToken);

            return;
        }

        if (!string.Equals(context.MeterId, clientId, StringComparison.Ordinal))
        {
            _logger.LogWarning(
                "Client {ClientId} published to {Topic}, which belongs to {TopicMeterId}. Dropping the message.",
                clientId,
                topic,
                context.MeterId);

            await TryPublishErrorAsync(
                clientId,
                ErrorCodes.NotAuthorized,
                $"Meter '{clientId}' may not publish to another meter's topic.",
                cancellationToken);

            return;
        }

        if (!_handlers.TryGetValue(context.Kind, out var handler))
        {
            _logger.LogWarning(
                "No handler is registered for {Kind} messages. Dropping the message from meter {MeterId}.",
                context.Kind,
                clientId);

            await TryPublishErrorAsync(
                clientId,
                ErrorCodes.Internal,
                $"The server has no handler for '{context.Kind}' messages.",
                cancellationToken);

            return;
        }

        try
        {
            await handler.HandleAsync(context, payload, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(
                exception,
                "Handler {Handler} failed on a {Kind} message from meter {MeterId}.",
                handler.GetType().Name,
                context.Kind,
                context.MeterId);

            await TryPublishErrorAsync(
                clientId,
                ErrorCodes.Internal,
                "The server could not process the message.",
                cancellationToken);
        }
    }

    /// <summary>
    /// Reports an error to a meter but only when the meter id can form a topic
    /// A client that connected with a nonsense id is logged and ignored there is nowhere valid to reply
    /// </summary>
    private async Task TryPublishErrorAsync(
        string meterId,
        string code,
        string message,
        CancellationToken cancellationToken)
    {
        if (!IsValidMeterId(meterId))
        {
            _logger.LogDebug("Cannot reply to client {ClientId} with {Code}: the id is not a meter id.", meterId, code);
            return;
        }

        await _publisher.PublishErrorAsync(
            meterId,
            new ErrorPayload { Code = code, Message = message },
            cancellationToken);
    }

    private static bool IsValidMeterId(string meterId)
    {
        try
        {
            _ = MeterTopics.GetStringForReadingByMeterId(meterId);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
