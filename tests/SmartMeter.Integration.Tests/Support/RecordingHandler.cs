using SmartMeter.Server.Messaging;

namespace SmartMeter.Integration.Tests.Support;

// A pretend message handler for the server. It does nothing with a message
// except remember it, so a test can check what the server passed on.
public sealed class RecordingHandler : IInboundHandler
{
    private readonly object _lock = new object();
    private readonly List<RecordedMessage> _messages = new List<RecordedMessage>();

    public RecordingHandler(MeterTopicKind kind)
    {
        Kind = kind;
    }

    public MeterTopicKind Kind { get; }

    public List<RecordedMessage> Messages
    {
        get { lock (_lock) { return new List<RecordedMessage>(_messages); } }
    }

    public Task HandleAsync(TopicContext context, string payload, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            _messages.Add(new RecordedMessage(context.MeterId, context.Kind, payload));
        }

        return Task.CompletedTask;
    }

    public Task WaitForMessagesAsync(int count)
    {
        return Wait.UntilAsync(() => Messages.Count >= count, count + " message(s) to reach the handler");
    }
}

public sealed class RecordedMessage
{
    public RecordedMessage(string meterId, MeterTopicKind kind, string payload)
    {
        MeterId = meterId;
        Kind = kind;
        Payload = payload;
    }

    public string MeterId { get; }

    public MeterTopicKind Kind { get; }

    public string Payload { get; }
}
