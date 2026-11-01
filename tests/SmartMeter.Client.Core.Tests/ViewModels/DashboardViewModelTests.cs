using SmartMeter.Client.Core.ViewModels;
using SmartMeter.Contracts.Messages;
using Xunit;

namespace SmartMeter.Client.Core.Tests.ViewModels;

public class DashboardViewModelTests
{
    [Fact]
    public void ApplyBillUpdatesTheMatchingMeter()
    {
        var dashboard = new DashboardViewModel();

        dashboard.ApplyBill(CreateBill("MTR-0001"));

        var meter = Assert.Single(dashboard.Meters);
        Assert.Equal("MTR-0001", meter.MeterId);
        Assert.True(meter.HasBill);
        Assert.False(meter.IsStale);
        Assert.Equal("Connected", meter.Status);
    }

    [Fact]
    public void MarkMeterStaleLeavesTheLastBillVisible()
    {
        var dashboard = new DashboardViewModel();
        dashboard.ApplyBill(CreateBill("MTR-0001"));

        dashboard.MarkMeterStale("MTR-0001");

        var meter = Assert.Single(dashboard.Meters);
        Assert.True(meter.HasBill);
        Assert.True(meter.IsStale);
        Assert.Equal("Stale bill", meter.Status);
    }

    [Fact]
    public void AddAlertKeepsTheAlertInTheFeed()
    {
        var dashboard = new DashboardViewModel();
        var payload = new GridAlertPayload
        {
            AlertId = "alert-1",
            Severity = AlertSeverity.Warning,
            Message = "Demand spike detected",
            RaisedAtUtc = DateTimeOffset.UtcNow
        };

        dashboard.AddAlert(payload);

        var alert = Assert.Single(dashboard.Alerts);
        Assert.Equal("alert-1", alert.AlertId);
        Assert.Equal(AlertSeverity.Warning, alert.Severity);
        Assert.Equal("Demand spike detected", alert.Message);
    }

    private static BillPayload CreateBill(string meterId) => new()
    {
        MeterId = meterId,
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
