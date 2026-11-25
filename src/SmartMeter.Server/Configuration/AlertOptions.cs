namespace SmartMeter.Server.Configuration;

public sealed record AlertOptions
{
    public required bool Enabled {get; init;}
    public required int IntervalSeconds {get; init;}
}
