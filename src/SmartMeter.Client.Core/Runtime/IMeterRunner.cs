using SmartMeter.Contracts.Messages;
using SmartMeter.Client.Core.Generation;

namespace SmartMeter.Client.Core.Runtime;

public interface IMeterRunner
{
    event Action<ConnectionState>? StateChanged;
    event Action<BillPayload>? BillReceived;
    event Action<GridAlertPayload>? GridAlertReceived;
    event Action<string>? ErrorOccurred;
    event Action<MeterReadingDraft>? ReadingSubmitted;

    string MeterId { get; }
    ConnectionState State { get; }

    Task RunAsync(CancellationToken cancellationToken = default);
}
