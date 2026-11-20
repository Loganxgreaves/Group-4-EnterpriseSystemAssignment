using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.ViewModels;


/// Represents one grid-alert payload in the dashboard alert collection.

public sealed class GridAlertEntry
{
    public string AlertId { get; init; } = string.Empty;

    public AlertSeverity Severity { get; init; }

    public string Message { get; init; } = string.Empty;

    public DateTimeOffset RaisedAtUtc { get; init; }

    public static GridAlertEntry FromPayload(GridAlertPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        return new GridAlertEntry
        {
            AlertId = payload.AlertId,
            Severity = payload.Severity,
            Message = payload.Message,
            RaisedAtUtc = payload.RaisedAtUtc
        };
    }
}
