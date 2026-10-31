using System.Collections.Concurrent;

namespace SmartMeter.Server.Transport;

/// <summary>
/// One meters live connection to the broker
/// </summary>
public sealed record MeterSession
{
    public required string MeterId { get; init; }

    public required string ClientId { get; init; }

    public string? Endpoint { get; init; }

    public required DateTimeOffset ConnectedAtUtc { get; init; }
}

/// <summary>
/// Remembers which meters are connected right now.
/// </summary>
public sealed class MeterSessionTracker
{
    private readonly ConcurrentDictionary<string, MeterSession> _sessions = new(StringComparer.Ordinal);
    private readonly TimeProvider _timeProvider;

    public MeterSessionTracker(TimeProvider? timeProvider = null) =>
        _timeProvider = timeProvider ?? TimeProvider.System;

    public int ConnectedCount => _sessions.Count;

    public bool IsConnected(string meterId) => _sessions.ContainsKey(meterId);

    /// <summary>
    /// Records a meter as connected. A reconnect replaces the previous session for the same meter,
    /// because the broker allows only one live connection per client id.
    /// </summary>
    public MeterSession Open(string meterId, string clientId, string? endpoint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(meterId);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);

        var session = new MeterSession
        {
            MeterId = meterId,
            ClientId = clientId,
            Endpoint = endpoint,
            ConnectedAtUtc = _timeProvider.GetUtcNow(),
        };

        _sessions[meterId] = session;
        return session;
    }

    /// <summary>
    /// Records a meter as disconnected and returns the session that was removed, or <c>null</c>
    /// if the meter had no session.
    /// </summary>
    /// <param name="clientId">
    /// When supplied, the session is removed only if it still belongs to that client id. A superseded
    /// connection that disconnects after its replacement must not remove the replacement's session.
    /// </param>
    public MeterSession? Close(string meterId, string? clientId = null)
    {
        if (!_sessions.TryGetValue(meterId, out var session))
        {
            return null;
        }

        if (clientId is not null && !string.Equals(session.ClientId, clientId, StringComparison.Ordinal))
        {
            return null;
        }

        return _sessions.TryRemove(new KeyValuePair<string, MeterSession>(meterId, session))
            ? session
            : null;
    }

    public IReadOnlyList<MeterSession> Snapshot() =>
        _sessions.Values.OrderBy(session => session.MeterId, StringComparer.Ordinal).ToArray();
}
