using SmartMeter.Client.Core.Generation;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.Transport;

public interface IMeterConnection
{
    event Action<BillPayload>? BillReceived;

    Task ConnectAsync(CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);
    Task SendReadingAsync(MeterReadingDraft reading, CancellationToken cancellationToken = default);
}
