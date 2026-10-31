namespace SmartMeter.Contracts;

public static class MeterTopics
{
    public const string GridAlert = "grid/alerts";

    public static string GetStringForReadingByMeterId(string meterId) => Build(meterId, "reading");

    public static string GetStringForBillingByMeterId(string meterId) => Build(meterId, "bill");

    public static string GetStringForGettingBillByMeterId(string meterId) => Build(meterId, "bill/get");

    public static string GetStringForCheckingErrorsByMeterId(string meterId) => Build(meterId, "error");

    public static string GetStringForCheckingStatusOfMeterByMeterId(string meterId) => Build(meterId, "status");

    public static bool TryParseTopic(string? topic, out string meterId, out string? section)
    {
        meterId = string.Empty;
        section = null;

        if (topic is null)
        {
            return false;
        }

        var parts = topic.Split('/');
        if ((parts.Length != 3 && parts.Length != 4) ||
            parts[0] != "meters" ||
            !IsValidMeterId(parts[1]))
        {
            return false;
        }

        var parsedSection = parts.Length == 4 && parts[2] == "bill" && parts[3] == "get"
            ? "bill/get"
            : parts.Length == 3 && parts[2] is "reading" or "bill" or "error" or "status"
                ? parts[2]
                : null;

        if (parsedSection is null)
        {
            return false;
        }

        meterId = parts[1];
        section = parsedSection;
        return true;
    }

    private static string Build(string meterId, string section)
    {
        if (!IsValidMeterId(meterId))
        {
            throw new ArgumentException("Meter ID must be MTR- followed by four ASCII digits.", nameof(meterId));
        }

        return $"meters/{meterId}/{section}";
    }

    private static bool IsValidMeterId(string? meterId) =>
        meterId is { Length: 8 } &&
        meterId.StartsWith("MTR-", StringComparison.Ordinal) &&
        meterId.AsSpan(4).IndexOfAnyExceptInRange('0', '9') < 0;
}
