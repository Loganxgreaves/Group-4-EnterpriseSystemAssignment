using CommunityToolkit.Mvvm.ComponentModel;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.ViewModels;

public partial class MeterPanelViewModel : ObservableObject
{
    [ObservableProperty]
    private string _meterId = string.Empty;

    [ObservableProperty]
    private BillPayload? _latestBill;

    [ObservableProperty]
    private bool _hasBill;

    [ObservableProperty]
    private bool _isStale;

    [ObservableProperty]
    private string _status = "Waiting for connection";

    public MeterPanelViewModel(string meterId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(meterId);
        _meterId = meterId;
    }

    public void ApplyBill(BillPayload bill)
    {
        ArgumentNullException.ThrowIfNull(bill);

        LatestBill = bill;
        HasBill = true;
        IsStale = false;
        Status = "Connected";
    }

    public void MarkStale()
    {
        IsStale = true;
        Status = "Stale bill";
    }
}
