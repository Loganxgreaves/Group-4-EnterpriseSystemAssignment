using Microsoft.Extensions.Configuration;
using SmartMeter.Server.Security;

namespace SmartMeter.Server.Configuration;

public sealed record ServerConfiguration
{
    public required ServerOptions Server { get; init; }
    public required IReadOnlyList<MeterCredential> Meters { get; init; }

    public static ServerConfiguration Load(IConfiguration configuration)
    {
        var server = configuration.GetSection("Server").Get<ServerOptions>()
                     ?? throw new InvalidOperationException("No 'Server' section in appsettings.json.");

        var meters = configuration.GetSection("Meters").Get<List<MeterCredential>>()
                     ?? throw new InvalidOperationException("No 'Meters' section in appsettings.json.");

        // your validation goes here, before the return

        return new ServerConfiguration { Server = server, Meters = meters };
    }
}