namespace SmartMeter.Contracts.Messages;

public sealed record BillGet;

public sealed record BillBandPayload
{
    public required string DisplayName { get; init; }
    public required string Window { get; init; }
    public required decimal PricePencePerKwh { get; init; }
    public required decimal PeriodKwh { get; init; }
    public required decimal EnergyPence { get; init; }
}

public sealed record BillPayload
{
    public required string MeterId { get; init; }
    public required string TariffPlanId { get; init; }
    public required decimal OpeningRegisterKwh { get; init; }
    public required decimal ClosingRegisterKwh { get; init; }
    public required decimal PeriodKwh { get; init; }
    public required decimal EffectivePencePerKwh { get; init; }
    public required decimal EnergyPence { get; init; }
    public required decimal StandingChargePence { get; init; }
    public required decimal NetAmountPence { get; init; }
    public required decimal VatRate { get; init; }
    public required decimal VatPence { get; init; }
    public required decimal AmountDue { get; init; }
    public required string Currency { get; init; }
    public required IReadOnlyList<BillBandPayload> Bands { get; init; }
    public required DateTimeOffset PeriodStartUtc { get; init; }
    public required DateTimeOffset GeneratedAtUtc { get; init; }
}