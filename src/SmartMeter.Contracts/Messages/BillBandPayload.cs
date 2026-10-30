namespace SmartMeter.Contracts.Messages;

public sealed record BillBandPayload
{
    public required string DisplayName { get; init; }
    public required string Window { get; init; }
    public required decimal PricePencePerKwh { get; init; }
    public required decimal PeriodKwh { get; init; }
    public required decimal EnergyPence { get; init; }
}
