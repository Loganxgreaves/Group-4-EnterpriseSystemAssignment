namespace SmartMeter.Server.Domain;

public sealed record MeterReading(
    string MeterId,
    long Sequence,
    decimal RegisterKwh,
    decimal InstantaneousWatts,
    DateTimeOffset ReadAtUtc);
