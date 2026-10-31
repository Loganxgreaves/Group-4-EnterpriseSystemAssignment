using SmartMeter.Contracts;

namespace SmartMeter.Server.Messaging;

/// <summary>
/// The kinds of topic a meter is allowed to publish to.
/// </summary>
public enum MeterTopicKind
{
    Reading,
    BillRequest,
    Bill,
    Error,
    Status,
}

/// <summary>
/// A topic that has been parsed into the meter it belongs to and the kind of message it carries.
/// </summary>
public sealed record TopicContext
{
    public required string MeterId { get; init; }

    public required MeterTopicKind Kind { get; init; }

    public required string Topic { get; init; }


    public static bool TryParse(string? topic, out TopicContext? context)
    {
        context = null;

        if (!MeterTopics.TryParseTopic(topic, out var meterId, out var section) || topic is null)
        {
            return false;
        }

        var kind = section switch
        {
            "reading" => MeterTopicKind.Reading,
            "bill/get" => MeterTopicKind.BillRequest,
            "bill" => MeterTopicKind.Bill,
            "error" => MeterTopicKind.Error,
            "status" => MeterTopicKind.Status,
            _ => (MeterTopicKind?)null,
        };

        if (kind is null)
        {
            return false;
        }

        context = new TopicContext
        {
            MeterId = meterId,
            Kind = kind.Value,
            Topic = topic,
        };

        return true;
    }
}
