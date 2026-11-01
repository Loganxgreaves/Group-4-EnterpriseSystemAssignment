using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using SmartMeter.Client.Core.Transport;
using SmartMeter.Client.Core.ViewModels;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly IMeterConnection _connection;

    [ObservableProperty]
    private BillPayload? _bill;

    [ObservableProperty]
    private bool _hasBill;

    [ObservableProperty]
    private string _status = "Starting sample meter connection...";

    public DashboardViewModel Dashboard { get; }

    public MainViewModel(IMeterConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        _connection = connection;
        Dashboard = new DashboardViewModel();
        Dashboard.AddMeter("MTR-0001");
        _connection.BillReceived += OnBillReceived;
    }

    public async Task StartAsync()
    {
        try
        {
            await _connection.ConnectAsync();
            Status = "Connected to sample meter";
            var panel = Dashboard.GetOrAddMeter("MTR-0001");
            panel.Status = "Connected";
        }
        catch (Exception exception)
        {
            Status = $"Connection failed: {exception.Message}";
            Dashboard.MarkMeterStale("MTR-0001");
        }
    }

    private void OnBillReceived(BillPayload bill)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Dashboard.ApplyBill(bill);
            Bill = bill;
            HasBill = true;
            Status = "Bill refreshed";
        });
    }
}
