using System.Text.RegularExpressions;

namespace SmartMeter.Contracts;

public static class MeterTopics
{
    public const string GridAlert = "grid/alerts";
    
    //meters/{id}/reading
    public static string GetStringForReadingByMeterId(string meterId)
    {
        return !IsValidMeterId(meterId) 
            ? throw new ArgumentException($"Invalid meter id: {meterId}") 
            : $"meters/{meterId}/reading";
    }

    //meters/{id}/bill
    public static string GetStringForBillingByMeterId(string meterId)
    {
        return !IsValidMeterId(meterId)
            ? throw new ArgumentException($"Invalid meter id: {meterId}")
            : $"meters/{meterId}/bill";
    }

    //meters/{id}/bill/get
    public static string GetStringForGettingBillByMeterId(string meterId)
    {
        return !IsValidMeterId(meterId)
            ? throw new ArgumentException($"Invalid meter id: {meterId}")
            : $"meters/{meterId}/bill/get";
    }

    //meters/{id}/error
    public static string GetStringForCheckingErrorsByMeterId(string meterId)
    {
        return !IsValidMeterId(meterId)
            ? throw new ArgumentException($"Invalid meter id: {meterId}")
            : $"meters/{meterId}/error";
    }

    //meters/{id}/status
    public static string GetStringForCheckingStatusOfMeterByMeterId(string meterId)
    {
        return !IsValidMeterId(meterId)
            ? throw new ArgumentException($"Invalid meter id: {meterId}")
            : $"meters/{meterId}/status";
    }
    
    private static bool IsValidMeterId(string meterId)
    {
        return !string.IsNullOrEmpty(meterId) && Regex.IsMatch(meterId, @"^MTR-\d{4}$");
    }
    
    public static bool TryParseTopic(string topic, out string meterId, out string? section)
    {
        var parts = topic.Split('/');
        
        if (parts.Length < 3 || parts[0] != "meters" || parts[2] == "" || !IsValidMeterId(parts[1]))
        {
            meterId = "";
            section = null;
            return false;
        }

        meterId = parts[1];
        section = string.Join("/", parts.Skip(2));

        return true;
    }
}