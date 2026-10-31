namespace SmartMeter.Server.Messaging;

/// <summary>
/// Handles one kind of inbound message. The router picks the handler from the topic, so a handler
/// never has to know which topics exist only what one of them means.
/// </summary>
public interface IInboundHandler
{
    /// <summary>The topic kind of the handler</summary>
    MeterTopicKind Kind { get; }

    /// <summary>
    /// Processes one message uses the payload to determine
    /// whether it is readable JSON and can report a malformed message rather than throwing
    /// </summary>
    Task HandleAsync(TopicContext context, string payload, CancellationToken cancellationToken = default);
}
