using SmartMeter.Client.Core.Resilience;
using SmartMeter.Client.Core.Runtime;
using SmartMeter.Client.Core.Transport;
using Xunit;

namespace SmartMeter.Client.Core.Tests.Runtime;

public class MeterRunnerTests
{
    [Fact]
    public async Task PermanentConnectionRefusalStopsWithoutRetrying()
    {
        var connection = new FailingMeterConnection(
            _ => throw new PermanentConnectionRefusedException("Credentials refused."));
        var runner = new MeterRunner(
            "MTR-0001",
            connection,
            retryPolicy: new RetryPolicy(new Random(42)));

        await Assert.ThrowsAsync<PermanentConnectionRefusedException>(
            () => runner.RunAsync());

        Assert.Equal(1, connection.ConnectCount);
        Assert.Equal(ConnectionState.Disconnected, runner.StateMachine.State);
    }

    [Fact]
    public async Task TemporaryConnectionFailureWaitsAndRetries()
    {
        var connection = new FailingMeterConnection(attempt =>
        {
            if (attempt == 1)
            {
                throw new TemporaryTransportException(
                    "Connection timed out.",
                    new TimeoutException());
            }
        });
        var runner = new MeterRunner(
            "MTR-0001",
            connection,
            retryPolicy: new RetryPolicy(new Random(42)));
        using var cancellation = new CancellationTokenSource();

        var runTask = runner.RunAsync(cancellation.Token);
        await connection.SecondConnection.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(2, connection.ConnectCount);
        await WaitForConnectedStateAsync(runner);
        Assert.Equal(ConnectionState.Connected, runner.StateMachine.State);

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runTask);
        Assert.Equal(1, connection.DisconnectCount);
    }

    private static async Task WaitForConnectedStateAsync(MeterRunner runner)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        while (runner.StateMachine.State != ConnectionState.Connected)
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    private sealed class FailingMeterConnection(Action<int> onConnect) : IMeterConnection
    {
        private readonly TaskCompletionSource _secondConnection =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public event Action<SmartMeter.Contracts.Messages.BillPayload>? BillReceived
        {
            add { }
            remove { }
        }
        public event Action<SmartMeter.Contracts.Messages.GridAlertPayload>? GridAlertReceived
        {
            add { }
            remove { }
        }
        public int ConnectCount { get; private set; }
        public int DisconnectCount { get; private set; }
        public Task SecondConnection => _secondConnection.Task;

        public Task ConnectAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ConnectCount++;
            onConnect(ConnectCount);
            if (ConnectCount == 2)
            {
                _secondConnection.TrySetResult();
            }

            return Task.CompletedTask;
        }

        public Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            DisconnectCount++;
            return Task.CompletedTask;
        }

        public Task SendReadingAsync(
            SmartMeter.Client.Core.Generation.MeterReadingDraft reading,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
