using System.Net;
using Microsoft.Extensions.Configuration;
using SmartMeter.Contracts;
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
        
        // Check bind address format
        if (string.IsNullOrWhiteSpace(server.BindAddress)|| !IPAddress.TryParse(server.BindAddress, out _))
        { 
            throw new InvalidOperationException("Server.BindAddress must be a valid IPv4 address.");
        }
        //Check port format
        if (server.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("Server.Port must be a positive number.");
        }
        
        //Check meterId is in correct format
        if (meters.Count == 0)
        {
            throw new InvalidOperationException("No 'Meter' section in appsettings.json.");
        }
        
        for (var i = 0; i < meters.Count; i++)
        {
            try
            {
                MeterTopics.GetStringForReadingByMeterId(meters[i].MeterId);
            }
            catch
            {
                throw new InvalidOperationException($"No meter '{meters[i].MeterId}' found in configuration.");
            }

            if (string.IsNullOrWhiteSpace(meters[i].TariffPlanId))
            {
                throw new InvalidOperationException($"Meters[{i}].TariffPlanId is missing.");
            }

        }
        //Check Salt is in correct format
        for (var i = 0; i < meters.Count; i++)
        {
            RequireBase64(meters[i].Salt, $"Meters[{i}].Salt", 16);
            RequireBase64(meters[i].KeyHash, $"Meters[{i}].KeyHash", 32);
        }
        
        var duplicate = meters.GroupBy(m => m.MeterId, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if(duplicate is not null)
            throw new InvalidOperationException($"Duplicate meter '{duplicate.Key}' found in configuration.");

        return new ServerConfiguration { Server = server, Meters = meters };
        
     
    }
    private static byte[] RequireBase64(string? value, string field, int expectedBytes)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"{field} is missing.");

        var buffer = new byte[value.Length];      // base64 text is always longer than the bytes it holds
        if (!Convert.TryFromBase64String(value, buffer, out var written))
            throw new InvalidOperationException($"{field} is not valid base64.");

        if (written != expectedBytes)
            throw new InvalidOperationException($"{field} must decode to {expectedBytes} bytes (got {written}).");

        return buffer[..written];
    }
}