using SmartMeter.Client.Core.Generation;
namespace SmartMeter.Client.Core.Transport;
public interface IMeterConnections
{
    Task ConnectAsync();
    Task DisconnectAsync();
    Task SendReadingAsync(MeterReadingDraft reading);
}