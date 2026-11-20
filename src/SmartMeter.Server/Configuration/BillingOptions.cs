namespace SmartMeter.Server.Configuration;

public sealed record BillingOptions
{
    public required decimal PricePencePerKwh { get; init; }
    public required decimal StandingChargePencePerDay { get; init; }
    public required decimal VatRate {get; init; }
}
