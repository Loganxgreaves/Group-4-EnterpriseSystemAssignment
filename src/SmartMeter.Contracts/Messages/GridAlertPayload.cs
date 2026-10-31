namespace SmartMeter.Contracts.Messages;

public sealed record GridAlertPayload
{
    public required string AlertId { get; init; }
    public required AlertSeverity Severity { get; init; }
    public required string Message { get; init; }
    public required DateTimeOffset RaisedAtUtc { get; init; }
}
