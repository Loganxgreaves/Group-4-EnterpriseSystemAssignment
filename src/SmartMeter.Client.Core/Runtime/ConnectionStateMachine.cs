namespace SmartMeter.Client.Core.Runtime;

/// <summary>
/// Tracks allowed transitions between connection states used by meter sessions and UI status.
/// </summary>
public class ConnectionStateMachine
{
    public ConnectionState State { get; private set; }

    public ConnectionStateMachine()
    {
        State = ConnectionState.Disconnected;
    }

    public void StartConnecting()
    {
        TransitionTo(ConnectionState.Connecting);
    }

    public void ConnectionSucceeded()
    {
        TransitionTo(ConnectionState.Connected);
    }

    public void ConnectionFailed()
    {
        TransitionTo(ConnectionState.WaitingToRetry);
    }

    public void ConnectionDegraded()
    {
        TransitionTo(ConnectionState.Degraded);
    }

    public void ConnectionDisconnected()
    {
        TransitionTo(ConnectionState.Disconnected);
    }

    private void TransitionTo(ConnectionState nextState)
    {
        bool isAllowed = (State, nextState) switch
        {
            (ConnectionState.Disconnected, ConnectionState.Connecting) => true,
            (ConnectionState.Connecting, ConnectionState.Connected or ConnectionState.WaitingToRetry or ConnectionState.Disconnected) => true,
            (ConnectionState.Connected, ConnectionState.Degraded or ConnectionState.Disconnected) => true,
            (ConnectionState.WaitingToRetry, ConnectionState.Connecting or ConnectionState.Disconnected) => true,
            (ConnectionState.Degraded, ConnectionState.WaitingToRetry or ConnectionState.Disconnected) => true,
            _ => false
        };

        if (!isAllowed)
        {
            throw new InvalidOperationException(
                $"Cannot change connection state from {State} to {nextState}.");
        }

        State = nextState;
    }
}