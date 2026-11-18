using SmartMeter.Client.Core.ViewModels;
using SmartMeter.Client.Core.Runtime;
using SmartMeter.Client.Core.Tests.Support;
using SmartMeter.Client.Core.Threading;
using SmartMeter.Contracts.Messages;
using Xunit;

namespace SmartMeter.Client.Core.Tests.ViewModels;

public class DashboardViewModelTests
{
    [Fact]
    public void DashboardCanHoldTwelveDistinctMeterPanels()
    {
        var dashboard = new DashboardViewModel();

        for (var number = 1; number <= 12; number++)
        {
            dashboard.AddMeter($"MTR-{number:0000}");
        }

        Assert.Equal(12, dashboard.Meters.Count);
        Assert.Equal(12, dashboard.Meters.Select(meter => meter.MeterId).Distinct().Count());
    }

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
    public void MeterPanelExposesP4BillDisplayValuesWithoutChangingPenceAmounts()
    {
        var panel = new MeterPanelViewModel("MTR-0001");
        var bill = CreateBill("MTR-0001") with
        {
            Bands =
            [
                new BillBandPayload
                {
                    DisplayName = "Day",
                    Window = "07:00-24:00",
                    PricePencePerKwh = 24m,
                    PeriodKwh = 1.25m,
                    EnergyPence = 30m
                }
            ]
        };

        Assert.True(panel.IsEmpty);
        Assert.Equal("Waiting for first bill", panel.EmptyState);

        panel.ApplyBill(bill);

        Assert.False(panel.IsEmpty);
        Assert.Equal("Current", panel.BillFreshness);
        Assert.Equal("1.25 kWh", panel.UsageDisplay);
        Assert.NotEmpty(panel.PeriodDisplay);
        Assert.Equal("£0.30", panel.EnergyCostDisplay);
        Assert.Equal("£0.50", panel.StandingChargeDisplay);
        Assert.Equal("£0.80", panel.NetAmountDisplay);
        Assert.Equal("£0.04", panel.VatDisplay);
        Assert.Equal("£0.84", panel.GrossTotalDisplay);
        Assert.Equal(80m, panel.LatestBill!.NetAmountPence);
        Assert.Equal(84m, panel.LatestBill.AmountDue);

        var band = Assert.Single(panel.BillBands);
        Assert.Equal("Day", band.DisplayName);
        Assert.Equal("1.25 kWh", band.Usage);
        Assert.Equal("£0.24 / kWh", band.UnitRate);
        Assert.Equal("£0.30", band.EnergyCost);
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

    [Fact]
    public void RunnerAlertsAppearNewestFirstAndAreDeduplicatedAcrossConnections()
    {
        var dashboard = new DashboardViewModel();
        var firstConnection = new FakeMeterConnection();
        var secondConnection = new FakeMeterConnection();
        var firstRunner = MeterRunnerFactory.Create("MTR-0001", firstConnection);
        var secondRunner = MeterRunnerFactory.Create("MTR-0002", secondConnection);
        var dispatcher = new InlineUiDispatcher();
        dashboard.AddMeter("MTR-0001", firstRunner, dispatcher);
        dashboard.AddMeter("MTR-0002", secondRunner, dispatcher);
        var earlier = new GridAlertPayload
        {
            AlertId = "alert-1",
            Severity = AlertSeverity.Warning,
            Message = "Earlier alert",
            RaisedAtUtc = DateTimeOffset.UtcNow
        };
        var later = earlier with { AlertId = "alert-2", Message = "Later alert" };

        firstConnection.PushGridAlert(earlier);
        firstConnection.PushGridAlert(later);
        secondConnection.PushGridAlert(earlier);

        Assert.Equal(2, dashboard.Alerts.Count);
        Assert.Equal("alert-2", dashboard.Alerts[0].AlertId);
        Assert.Equal("alert-1", dashboard.Alerts[1].AlertId);
    }

    [Fact]
    public void AlertFeedRetainsOnlyTheMostRecentFiftyAlerts()
    {
        var dashboard = new DashboardViewModel();

        for (var number = 0; number < 51; number++)
        {
            dashboard.AddAlert(new GridAlertPayload
            {
                AlertId = $"alert-{number}",
                Severity = AlertSeverity.Warning,
                Message = $"Alert {number}",
                RaisedAtUtc = DateTimeOffset.UtcNow.AddSeconds(number)
            });
        }

        Assert.Equal(50, dashboard.Alerts.Count);
        Assert.Equal("alert-50", dashboard.Alerts[0].AlertId);
        Assert.Equal("alert-1", dashboard.Alerts[^1].AlertId);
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

    private sealed class InlineUiDispatcher : IUiDispatcher
    {
        public void Post(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            action();
        }
    }
}
