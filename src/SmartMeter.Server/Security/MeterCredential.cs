namespace SmartMeter.Server.Security;

public sealed record MeterCredential
{
    public required string MeterId { get; init; }
    public required string Salt { get; init; }
    public required string KeyHash { get; init; }

    /// <summary>
    /// The tariff this meter is billed on a temporary home: #17's seed data will own tariffs.
    /// </summary>
    public string TariffPlanId { get; init; } = DefaultTariffPlanId;

    public const string DefaultTariffPlanId = "standard";
}
