using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Runtime;
using SmartMeter.Client.Core.Threading;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Core.ViewModels;


/// Represents the data and connection state displayed for one meter panel, including
/// live demand, bill details, communication status, and stale-bill recovery.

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
    private bool _isDegraded;

    [ObservableProperty]
    private string _status = "Waiting for connection";

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private int _currentPowerWatts;

    [ObservableProperty]
    private ObservableCollection<BillBandViewModel> _billBands = [];

    private IMeterRunner? _runner;
    private IUiDispatcher? _dispatcher;

    public MeterPanelViewModel(string meterId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(meterId);
        _meterId = meterId;
    }

    public string EmptyState => HasBill ? string.Empty : "Waiting for first bill";
    public bool IsEmpty => !HasBill;
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public string BillFreshness => IsStale ? "Out of date" : "Current";
    public string UsageDisplay => LatestBill is null
        ? string.Empty
        : $"{LatestBill.PeriodKwh.ToString("N2", CultureInfo.GetCultureInfo("en-GB"))} kWh";
    public string PeriodDisplay => LatestBill is null
        ? string.Empty
        : $"{LatestBill.PeriodStartUtc.ToString("d MMM yyyy", CultureInfo.GetCultureInfo("en-GB"))} – " +
          LatestBill.GeneratedAtUtc.ToString("d MMM yyyy", CultureInfo.GetCultureInfo("en-GB"));
    public string EnergyCostDisplay => FormatPounds(LatestBill?.EnergyPence);
    public string StandingChargeDisplay => FormatPounds(LatestBill?.StandingChargePence);
    public string NetAmountDisplay => FormatPounds(LatestBill?.NetAmountPence);
    public string VatDisplay => FormatPounds(LatestBill?.VatPence);
    public string GrossTotalDisplay => FormatPounds(LatestBill?.AmountDue);

    // Bill binding section: turn a server bill into formatted UK currency and panel properties.
    partial void OnLatestBillChanged(BillPayload? value)
    {
        OnPropertyChanged(nameof(EmptyState));
        OnPropertyChanged(nameof(UsageDisplay));
        OnPropertyChanged(nameof(PeriodDisplay));
        OnPropertyChanged(nameof(EnergyCostDisplay));
        OnPropertyChanged(nameof(StandingChargeDisplay));
        OnPropertyChanged(nameof(NetAmountDisplay));
        OnPropertyChanged(nameof(VatDisplay));
        OnPropertyChanged(nameof(GrossTotalDisplay));
        BillBands = value is null
            ? []
            : new ObservableCollection<BillBandViewModel>(
                value.Bands.Select(band => new BillBandViewModel(band)));
    }

    partial void OnHasBillChanged(bool value)
    {
        OnPropertyChanged(nameof(EmptyState));
        OnPropertyChanged(nameof(IsEmpty));
    }

    partial void OnIsStaleChanged(bool value)
    {
        OnPropertyChanged(nameof(BillFreshness));
    }

    partial void OnErrorMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasError));
    }

    public void ApplyBill(BillPayload bill)
    {
        ArgumentNullException.ThrowIfNull(bill);

        LatestBill = bill;
        HasBill = true;
        IsStale = false;
        IsDegraded = false;
        ErrorMessage = null;
        Status = "Connected";
    }

    public void MarkStale()
    {
        IsStale = true;
        Status = "Stale bill";
    }

    public void SetError(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ErrorMessage = message;
        Status = "Connection error";
        if (HasBill)
        {
            IsStale = true;
        }
    }

    public void AttachRunner(IMeterRunner runner, IUiDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(dispatcher);
        if (!string.Equals(runner.MeterId, MeterId, StringComparison.Ordinal))
        {
            throw new ArgumentException("Runner meter ID does not match this panel.", nameof(runner));
        }

        if (_runner is not null)
        {
            _runner.StateChanged -= OnStateChanged;
            _runner.BillReceived -= OnBillReceived;
            _runner.ErrorOccurred -= OnErrorOccurred;
            _runner.ReadingSubmitted -= OnReadingSubmitted;
        }

        _runner = runner;
        _dispatcher = dispatcher;
        _runner.StateChanged += OnStateChanged;
        _runner.BillReceived += OnBillReceived;
        _runner.ErrorOccurred += OnErrorOccurred;
        _runner.ReadingSubmitted += OnReadingSubmitted;
        dispatcher.Post(() => UpdateConnectionState(runner.State));
    }

    private void UpdateConnectionState(ConnectionState state)
    {
        // Status section: keep the last bill visible while clearly marking recovery and disconnection states.
        switch (state)
        {
            case ConnectionState.Connecting:
                Status = IsStale ? "Reconnecting; last bill is out of date" : "Connecting";
                break;
            case ConnectionState.Connected:
                IsDegraded = false;
                ErrorMessage = null;
                Status = IsStale ? "Connected; waiting for an updated bill" : "Connected";
                break;
            case ConnectionState.Degraded:
                IsDegraded = true;
                if (HasBill)
                {
                    MarkStale();
                }
                else
                {
                    Status = "Connection interrupted";
                }
                break;
            case ConnectionState.WaitingToRetry:
                ErrorMessage = "Broker unavailable; retrying automatically.";
                Status = IsStale ? "Retrying; last bill is out of date" : "Retrying connection";
                break;
            case ConnectionState.Disconnected:
                if (!IsStale && HasBill)
                {
                    ErrorMessage = "Disconnected from broker.";
                }
                Status = IsStale ? "Disconnected; last bill is out of date" : "Disconnected";
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown connection state.");
        }
    }

    private void OnStateChanged(ConnectionState state)
    {
        _dispatcher?.Post(() => UpdateConnectionState(state));
    }

    private void OnBillReceived(BillPayload bill)
    {
        _dispatcher?.Post(() => ApplyBill(bill));
    }

    private void OnErrorOccurred(string message)
    {
        _dispatcher?.Post(() => SetError(message));
    }

    private void OnReadingSubmitted(MeterReadingDraft reading)
    {
        _dispatcher?.Post(() => CurrentPowerWatts = reading.PowerWatts);
    }

    private static string FormatPounds(decimal? amountPence) =>
        amountPence is null
            ? string.Empty
            : (amountPence.Value / 100m).ToString("C2", CultureInfo.GetCultureInfo("en-GB"));
}
