using SmartMeter.Server.Security;

namespace SmartMeter.Server.Configuration;

public sealed record ServerOptions
{
    public required string BindAddress { get; init; }
    public required int Port { get; init; }
}




