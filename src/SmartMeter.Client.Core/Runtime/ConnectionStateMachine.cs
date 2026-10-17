namespace SmartMeter.Client.Core.Runtime;
// Controls machine connection state changes
public class ConnectionStateMachine
{
    public ConnectionState State { get; private set; }
    // constructor initializes the  machine state, client starts in disconnected state
    public ConnectionStateMachine()
    {
        State = ConnectionState.Disconnected;
    }
    public void StartConnecting()
    {
        State = ConnectionState.Connecting;
    }
    public void ConnectionSucceeded()
    {
        State = ConnectionState.Connected;
    }
    public void ConnectionFailed()
    {
        State = ConnectionState.WaitingToRetry;
    }
    public void ConnectionDegraded()
    {
        State = ConnectionState.Degraded;
    }
}