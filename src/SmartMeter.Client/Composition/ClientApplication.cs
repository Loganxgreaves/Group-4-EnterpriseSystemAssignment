using System.Text.Json;
using SmartMeter.Client.Core.Configuration;

namespace SmartMeter.Client.Composition;

/// <summary>
/// Loads appsettings and command-line overrides and constructs the client host.
/// </summary>
public static class ClientApplication
{
    public static ClientHost CreateHost(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var settingsPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        using var settingsStream = File.OpenRead(settingsPath);
        var defaults = JsonSerializer.Deserialize<CommandLineOptions>(
            settingsStream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("The appsettings.json file contains no client settings.");

        return ClientHost.Create(CommandLineOptions.Parse(args, defaults));
    }
}
