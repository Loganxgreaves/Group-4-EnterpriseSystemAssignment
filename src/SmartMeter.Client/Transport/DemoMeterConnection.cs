using SmartMeter.Client.Core.Generation;
using SmartMeter.Client.Core.Transport;
using SmartMeter.Contracts.Messages;

namespace SmartMeter.Client.Transport;


/// Provides a local in-memory connection for demo and UI testing without an MQTT broker.

public sealed class DemoMeterConnection : IMeterConnection
{
    private bool _isConnected;

    public event Action<BillPayload>? BillReceived;
    public event Action<GridAlertPayload>? GridAlertReceived
    {
        add { }
        remove { }
    }

    public Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _isConnected = true;
        BillReceived?.Invoke(CreateSampleBill());
        return Task.CompletedTask;
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        _isConnected = false;
        return Task.CompletedTask;
    }

    public Task SendReadingAsync(
        MeterReadingDraft reading,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_isConnected)
        {
            throw new InvalidOperationException("The demo meter connection is not connected.");
        }

        return Task.CompletedTask;
    }

    private static BillPayload CreateSampleBill() =>
        new()
        {
            MeterId = "MTR-0001",
            TariffPlanId = "DEMO",
            OpeningRegisterKwh = 1000m,
            ClosingRegisterKwh = 1001.25m,
            PeriodKwh = 1.25m,
            EffectivePencePerKwh = 24m,
            EnergyPence = 30m,
            StandingChargePence = 50m,
            NetAmountPence = 80m,
            VatRate = 0.05m,
            VatPence = 4m,
            AmountDue = 84m,
            Currency = "GBP",
            Bands = [],
            PeriodStartUtc = DateTimeOffset.UtcNow.AddDays(-1),
            GeneratedAtUtc = DateTimeOffset.UtcNow
        };
}
