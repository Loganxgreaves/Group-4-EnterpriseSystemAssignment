using SmartMeter.Client.Core.Generation;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.Transport;


/// Separates meter runtime logic from the MQTT implementation and test/demo transports.

public interface IMeterConnection
{
    event Action<BillPayload>? BillReceived;
    event Action<GridAlertPayload>? GridAlertReceived;

    Task ConnectAsync(CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);
    Task SendReadingAsync(MeterReadingDraft reading, CancellationToken cancellationToken = default);
}
