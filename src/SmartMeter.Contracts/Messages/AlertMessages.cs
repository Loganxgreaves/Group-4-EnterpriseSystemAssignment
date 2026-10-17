namespace SmartMeter.Contracts.Messages;

public enum AlertSeverity
{
    Advisory = 0,
    Warning = 1,
    Critical = 2
}

public sealed record GridAlertPayload
{
    public required string AlertId { get; init; }
    public required AlertSeverity Severity { get; init; }
    public required string Message { get; init; }
    public required DateTimeOffset RaisedAtUtc { get; init; }
}