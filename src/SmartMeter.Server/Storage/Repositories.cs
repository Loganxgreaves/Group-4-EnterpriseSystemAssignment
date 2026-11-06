using SmartMeter.Server.Domain;

namespace SmartMeter.Server.Storage;

/// <summary>Seam 2: storage promises consumed by server handlers and domain services.</summary>
public interface IMeterRepository
{
    /// <summary>Returns null when the meter does not exist. Saving replaces a meter with the same ID.</summary>
    Task<Meter?> GetByIdAsync(string meterId, CancellationToken cancellationToken = default);
    Task SaveAsync(Meter meter, CancellationToken cancellationToken = default);
}

public interface IMeterReadingRepository
{
    /// <summary>Appends a reading. A meter ID and sequence pair may be stored only once.</summary>
    Task SaveAsync(MeterReading reading, CancellationToken cancellationToken = default);

    /// <summary>Returns null when there are no readings for this meter.</summary>
    Task<MeterReading?> GetLatestAsync(string meterId, CancellationToken cancellationToken = default);

    /// <summary>Returns a snapshot in insertion order, empty for an unknown meter.</summary>
    Task<IReadOnlyList<MeterReading>> GetByMeterAsync(string meterId, CancellationToken cancellationToken = default);
}

public interface IReadingOutcomeRepository
{
    /// <summary>Appends a processing result. Rejected results do not replace the latest bill.</summary>
    Task SaveAsync(ReadingOutcome outcome, CancellationToken cancellationToken = default);

    /// <summary>Returns the most recently stored processing result, or null.</summary>
    Task<ReadingOutcome?> GetLatestOutcomeAsync(string meterId, CancellationToken cancellationToken = default);

    /// <summary>Returns the most recently stored bill, or null, even after a rejected reading.</summary>
    Task<Bill?> GetLatestBillAsync(string meterId, CancellationToken cancellationToken = default);
}
