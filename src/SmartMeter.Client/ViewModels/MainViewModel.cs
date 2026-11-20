using CommunityToolkit.Mvvm.ComponentModel;
using SmartMeter.Client.Core.Runtime;
using SmartMeter.Client.Core.Threading;
using SmartMeter.Client.Core.ViewModels;

namespace SmartMeter.Client.ViewModels;


/// Owns application startup/shutdown and runs every meter session for the dashboard.

public partial class MainViewModel : ViewModelBase
{
    private readonly IReadOnlyList<IMeterRunner> _runners;
    private readonly IUiDispatcher _dispatcher;
    private readonly CancellationTokenSource _shutdown = new();
    private Task? _runTask;

    [ObservableProperty]
    private string _status = "Starting sample meter connection...";

    public DashboardViewModel Dashboard { get; }

    public MainViewModel(
        IEnumerable<IMeterRunner> runners,
        IUiDispatcher dispatcher,
        string? startupError = null)
    {
        ArgumentNullException.ThrowIfNull(runners);
        ArgumentNullException.ThrowIfNull(dispatcher);
        _runners = runners.ToArray();
        _dispatcher = dispatcher;
        Dashboard = new DashboardViewModel();
        foreach (var runner in _runners)
        {
            Dashboard.AddMeter(runner.MeterId, runner, dispatcher);
        }

        if (startupError is not null)
        {
            _status = startupError;
        }
        else
        {
            _status = $"Starting {_runners.Count} meter{(_runners.Count == 1 ? string.Empty : "s")}...";
        }
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_runTask is not null)
        {
            throw new InvalidOperationException("The client host has already been started.");
        }

        _runTask = RunAllAsync(cancellationToken);
        return _runTask;
    }

    public async Task StopAsync()
    {
        await _shutdown.CancelAsync();
        if (_runTask is not null)
        {
            try
            {
                await _runTask;
            }
            catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
            {
            }
        }
    }

    private async Task RunAllAsync(CancellationToken cancellationToken)
    {
        if (_runners.Count == 0)
        {
            return;
        }

        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _shutdown.Token);
        try
        {
            await Task.WhenAll(_runners.Select(runner => RunMeterAsync(runner, linkedCancellation.Token)));
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
        {
        }
    }

    private async Task RunMeterAsync(IMeterRunner runner, CancellationToken cancellationToken)
    {
        try
        {
            await runner.RunAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _dispatcher.Post(() =>
            {
                var panel = Dashboard.GetOrAddMeter(runner.MeterId);
                panel.SetError(exception.Message);
                Status = $"Meter {runner.MeterId} failed: {exception.Message}";
            });
        }
    }
}
