using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SmartMeter.Client.Core.Runtime;
using SmartMeter.Client.Core.Threading;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.ViewModels;


/// Aggregates all meter panels and grid alerts for the dashboard, and routes server
/// events to the appropriate meter or shared alert collection.

public partial class DashboardViewModel : ObservableObject
{
    private const int MaxAlertCount = 50;

    [ObservableProperty]
    private ObservableCollection<MeterPanelViewModel> _meters = [];

    [ObservableProperty]
    private ObservableCollection<GridAlertEntry> _alerts = [];

    public DashboardViewModel()
    {
        Meters = [];
        Alerts = [];
    }

    public MeterPanelViewModel AddMeter(
        string meterId,
        IMeterRunner? runner = null,
        IUiDispatcher? dispatcher = null)
    {
        var meter = new MeterPanelViewModel(meterId);
        if (runner is not null)
        {
            ArgumentNullException.ThrowIfNull(dispatcher);
            meter.AttachRunner(runner, dispatcher);
            runner.GridAlertReceived += alert => dispatcher.Post(() => AddAlert(alert));
        }

        Meters.Add(meter);
        return meter;
    }

    public MeterPanelViewModel GetOrAddMeter(string meterId)
    {
        var existing = Meters.FirstOrDefault(m => string.Equals(m.MeterId, meterId, StringComparison.Ordinal));
        if (existing is not null)
        {
            return existing;
        }

        return AddMeter(meterId);
    }

    public void ApplyBill(BillPayload bill)
    {
        ArgumentNullException.ThrowIfNull(bill);

        var panel = GetOrAddMeter(bill.MeterId);
        panel.ApplyBill(bill);
        panel.Status = "Connected";
    }

    public void MarkMeterStale(string meterId)
    {
        var panel = GetOrAddMeter(meterId);
        panel.MarkStale();
    }

    public void AddAlert(GridAlertPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (Alerts.Any(alert => string.Equals(alert.AlertId, payload.AlertId, StringComparison.Ordinal)))
        {
            return;
        }

        Alerts.Insert(0, GridAlertEntry.FromPayload(payload));
        if (Alerts.Count > MaxAlertCount)
        {
            Alerts.RemoveAt(Alerts.Count - 1);
        }
    }
}
