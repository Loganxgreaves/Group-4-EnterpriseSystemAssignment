namespace SmartMeter.Server.Domain;

/// <summary>The result of processing one submitted reading, including any bill produced.</summary>
public sealed record ReadingOutcome
{
    public required string MeterId { get; init; }
    public required long Sequence { get; init; }
    public required bool Accepted { get; init; }
    public string? ErrorCode { get; init; }
    public Bill? Bill { get; init; }
}
