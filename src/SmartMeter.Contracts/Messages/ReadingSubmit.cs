namespace SmartMeter.Contracts.Messages;

public sealed record ReadingSubmit
{
    public required long Sequence { get; init; }
    public required decimal RegisterKwh { get; init; }
    public required decimal InstantaneousWatts { get; init; }
    public required DateTimeOffset ReadAtUtc { get; init; }
}
