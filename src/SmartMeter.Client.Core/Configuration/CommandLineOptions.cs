namespace SmartMeter.Client.Core.Configuration;


/// Defines startup defaults and command-line parsing for broker address and meter credentials.

public sealed record CommandLineOptions
{
    public int MeterCount { get; init; } = 1;
    public string BrokerHost { get; init; } = "localhost";
    public int BrokerPort { get; init; } = 5061;
    public string ApiKey { get; init; } = string.Empty;
    public Dictionary<string, string> ApiKeys { get; init; } = new(StringComparer.Ordinal);

    public string GetApiKeyForMeter(string meterId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(meterId);
        var environmentVariable = $"SMARTMETER_API_KEY_{meterId.Replace('-', '_')}";
        var environmentKey = Environment.GetEnvironmentVariable(environmentVariable);
        if (environmentKey is not null)
        {
            return environmentKey;
        }

        if (!string.IsNullOrWhiteSpace(ApiKey))
        {
            return ApiKey;
        }

        return ApiKeys.TryGetValue(meterId, out var meterApiKey) ? meterApiKey : string.Empty;
    }

    public static CommandLineOptions Parse(
        IReadOnlyList<string> args,
        CommandLineOptions? defaults = null)
    {
        ArgumentNullException.ThrowIfNull(args);

        var options = defaults ?? new CommandLineOptions();
        for (var index = 0; index < args.Count; index++)
        {
            var value = args[index];
            switch (value)
            {
                case "--meters":
                    options = options with { MeterCount = ParseInteger(args, ref index, value) };
                    break;
                case "--broker-host":
                    options = options with { BrokerHost = ParseValue(args, ref index, value) };
                    break;
                case "--broker-port":
                    options = options with { BrokerPort = ParseInteger(args, ref index, value) };
                    break;
                case "--api-key":
                    options = options with { ApiKey = ParseValue(args, ref index, value) };
                    break;
                default:
                    throw new ArgumentException($"Unknown command-line option '{value}'.", nameof(args));
            }
        }

        if (options.MeterCount is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(args), "--meters must be between 1 and 12.");
        }

        if (string.IsNullOrWhiteSpace(options.BrokerHost))
        {
            throw new ArgumentException("--broker-host cannot be empty.", nameof(args));
        }

        if (options.BrokerPort is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(args), "--broker-port must be between 1 and 65535.");
        }

        return options;
    }

    private static string ParseValue(IReadOnlyList<string> args, ref int index, string option)
    {
        if (++index >= args.Count || string.IsNullOrWhiteSpace(args[index]))
        {
            throw new ArgumentException($"Option '{option}' requires a value.", nameof(args));
        }

        return args[index];
    }

    private static int ParseInteger(IReadOnlyList<string> args, ref int index, string option)
    {
        var value = ParseValue(args, ref index, option);
        if (!int.TryParse(value, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed))
        {
            throw new ArgumentException($"Option '{option}' requires an integer value.", nameof(args));
        }

        return parsed;
    }
}
