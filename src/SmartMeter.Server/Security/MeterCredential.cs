namespace SmartMeter.Server.Security;

public sealed record MeterCredential
{
    public required string MeterId { get; init; }
    public required string Salt { get; init; }
    public required string KeyHash { get; init; }
}