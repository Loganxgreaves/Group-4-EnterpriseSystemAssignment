using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartMeter.Contracts.Messages;
using SmartMeter.Server.Alerts;
using SmartMeter.Server.Configuration;
using SmartMeter.Server.Messaging;
using Xunit;

namespace SmartMeter.Server.Tests.Alerts;

public class GridAlertPublisherTests
{
    private readonly IMeterPublisher _publisher = Substitute.For<IMeterPublisher>();

    private GridAlertPublisher Create(TimeProvider? timeProvider = null) => new(
        _publisher,
        new AlertOptions { Enabled = true, IntervalSeconds = 20 },
        NullLogger<GridAlertPublisher>.Instance,
        timeProvider);

    [Fact]
    public async Task PublishesAGridAlert()
    {
        await Create().PublishAsync(CancellationToken.None);

        await _publisher.Received(1).PublishGridAlertAsync(
            Arg.Is<GridAlertPayload>(alert =>
                !string.IsNullOrWhiteSpace(alert.AlertId)
                && !string.IsNullOrWhiteSpace(alert.Message)
                && alert.RaisedAtUtc > DateTimeOffset.UtcNow.AddMinutes(-1)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RotatesSeverityOnEachAlert()
    {
        var publisher = Create();

        var first = await publisher.PublishAsync(CancellationToken.None);
        var second = await publisher.PublishAsync(CancellationToken.None);
        var third = await publisher.PublishAsync(CancellationToken.None);
        var fourth = await publisher.PublishAsync(CancellationToken.None);

        Assert.Equal(AlertSeverity.Advisory, first.Severity);
        Assert.Equal(AlertSeverity.Warning, second.Severity);
        Assert.Equal(AlertSeverity.Critical, third.Severity);
        Assert.Equal(AlertSeverity.Advisory, fourth.Severity);
    }
}
