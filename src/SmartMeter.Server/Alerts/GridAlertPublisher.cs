using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartMeter.Contracts.Messages;
using SmartMeter.Server.Configuration;
using SmartMeter.Server.Messaging;

namespace SmartMeter.Server.Alerts;

public sealed class GridAlertPublisher(
    IMeterPublisher publisher,
    AlertOptions options,
    ILogger<GridAlertPublisher> logger,
    TimeProvider? timeProvider = null): BackgroundService
{
    private static readonly (AlertSeverity Severity, string Message)[] Alerts =
    [
        (AlertSeverity.Advisory, "Grid frequency is low; expect brief voltage sags."),
        (AlertSeverity.Warning, "Supply is under strain in your area."),
        (AlertSeverity.Critical, "Grid fault detected; consumption may be interrupted."),
    ];

    private readonly ILogger<GridAlertPublisher> _logger = logger;
    private readonly AlertOptions _options = options;
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly IMeterPublisher _publisher = publisher;

    private int _next;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.IntervalSeconds), _timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await PublishAsync(stoppingToken);
        }
    }

    public async Task<GridAlertPayload> PublishAsync(CancellationToken cancellationToken)
    {
        var (severity, message) = Alerts[_next];
        _next = (_next + 1) % Alerts.Length;

        var alert = new GridAlertPayload
        {
            AlertId = Guid.NewGuid().ToString(),
            Severity = severity,
            Message = message,
            RaisedAtUtc = _timeProvider.GetUtcNow(),
        };
        await _publisher.PublishGridAlertAsync(alert, cancellationToken);
        _logger.LogInformation(
            "Published {Severity} grid alert {AlertId}: {Message}",
            alert.Severity,
            alert.AlertId,
            alert.Message);
        return alert;
    }
}
