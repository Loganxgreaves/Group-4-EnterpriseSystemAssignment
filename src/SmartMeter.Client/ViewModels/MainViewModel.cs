using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using SmartMeter.Client.Core.Transport;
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

    public MainViewModel(IMeterConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        _connection = connection;
        _connection.BillReceived += OnBillReceived;
    }

    public async Task StartAsync()
    {
        try
        {
            await _connection.ConnectAsync();
            Status = "Connected to sample meter";
        }
        catch (Exception exception)
        {
            Status = $"Connection failed: {exception.Message}";
        }
    }

    private void OnBillReceived(BillPayload bill)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Bill = bill;
            HasBill = true;
        });
    }
}
