namespace SmartMeter.Client.Core.Runtime;

// A fixed list of all the states that a client can be in, based on its connection state to the server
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