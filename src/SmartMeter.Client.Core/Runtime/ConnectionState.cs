namespace SmartMeter.Client.Core.Runtime;

/// <summary>
/// Describes the current transport state displayed for a meter session.
/// </summary>
public enum ConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    //waiting before another connection attempt
    WaitingToRetry,
    //connection was lost but the client still has old data

    Degraded
}