using SmartMeter.Server.Domain;

namespace SmartMeter.Server.Storage;

/// <summary>A single, thread-safe store shared by all three repository interfaces.</summary>
public sealed class InMemoryRepositories : IMeterRepository, IMeterReadingRepository, IReadingOutcomeRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Meter> _meters = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<MeterReading>> _readings = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ReadingOutcome>> _outcomes = new(StringComparer.Ordinal);

    public Task<Meter?> GetByIdAsync(string meterId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(meterId);
        lock (_gate)
            return Task.FromResult(_meters.GetValueOrDefault(meterId));
    }

    public Task SaveAsync(Meter meter, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(meter);
        ArgumentException.ThrowIfNullOrWhiteSpace(meter.MeterId);
        lock (_gate)
            _meters[meter.MeterId] = meter;
        return Task.CompletedTask;
    }

    public Task SaveAsync(MeterReading reading, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentException.ThrowIfNullOrWhiteSpace(reading.MeterId);
        lock (_gate)
        {
            if (!_readings.TryGetValue(reading.MeterId, out var entries))
                _readings[reading.MeterId] = entries = new List<MeterReading>();

            if (entries.Exists(item => item.Sequence == reading.Sequence))
                throw new InvalidOperationException($"Reading {reading.Sequence} already exists for {reading.MeterId}.");

            entries.Add(reading);
        }
        return Task.CompletedTask;
    }

    public Task<MeterReading?> GetLatestAsync(string meterId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(meterId);
        lock (_gate)
            return Task.FromResult(_readings.TryGetValue(meterId, out var entries) && entries.Count > 0
                ? entries[^1] : null);
    }

    public Task<IReadOnlyList<MeterReading>> GetByMeterAsync(string meterId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(meterId);
        lock (_gate)
        {
            IReadOnlyList<MeterReading> snapshot = _readings.TryGetValue(meterId, out var entries)
                ? entries.ToArray() : Array.Empty<MeterReading>();
            return Task.FromResult(snapshot);
        }
    }

    public Task SaveAsync(ReadingOutcome outcome, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentException.ThrowIfNullOrWhiteSpace(outcome.MeterId);
        if (outcome.Bill is not null && !string.Equals(outcome.MeterId, outcome.Bill.MeterId, StringComparison.Ordinal))
            throw new ArgumentException("The bill must belong to the outcome's meter.", nameof(outcome));

        lock (_gate)
        {
            if (!_outcomes.TryGetValue(outcome.MeterId, out var entries))
                _outcomes[outcome.MeterId] = entries = new List<ReadingOutcome>();
            entries.Add(Copy(outcome));
        }
        return Task.CompletedTask;
    }

    public Task<ReadingOutcome?> GetLatestOutcomeAsync(string meterId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(meterId);
        lock (_gate)
            return Task.FromResult(_outcomes.TryGetValue(meterId, out var entries) && entries.Count > 0
                ? Copy(entries[^1]) : null);
    }

    public Task<Bill?> GetLatestBillAsync(string meterId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(meterId);
        lock (_gate)
        {
            if (_outcomes.TryGetValue(meterId, out var entries))
            {
                for (var index = entries.Count - 1; index >= 0; index--)
                    if (entries[index].Bill is { } bill)
                        return Task.FromResult<Bill?>(Copy(bill));
            }
            return Task.FromResult<Bill?>(null);
        }
    }

    private static ReadingOutcome Copy(ReadingOutcome outcome) => outcome with
    {
        Bill = outcome.Bill is null ? null : Copy(outcome.Bill)
    };

    private static Bill Copy(Bill bill) => bill with { Bands = bill.Bands.ToArray() };
}
