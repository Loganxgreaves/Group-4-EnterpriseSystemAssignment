using SmartMeter.Client.Core.Runtime;
using Xunit;

namespace SmartMeter.Client.Core.Tests.Runtime;

public class ConnectionStateMachineTests
{
    [Fact]
    public void StartsDisconnected()
    {
        var stateMachine = new ConnectionStateMachine();

        Assert.Equal(ConnectionState.Disconnected, stateMachine.State);
    }

    [Fact]
    public void SuccessfulConnectionMovesThroughConnectingToConnected()
    {
        var stateMachine = new ConnectionStateMachine();

        stateMachine.StartConnecting();
        Assert.Equal(ConnectionState.Connecting, stateMachine.State);

        stateMachine.ConnectionSucceeded();
        Assert.Equal(ConnectionState.Connected, stateMachine.State);
    }

    [Fact]
    public void FailedConnectionCanRetryAndReconnect()
    {
        var stateMachine = new ConnectionStateMachine();

        stateMachine.StartConnecting();
        stateMachine.ConnectionFailed();
        Assert.Equal(ConnectionState.WaitingToRetry, stateMachine.State);

        stateMachine.StartConnecting();
        stateMachine.ConnectionSucceeded();
        Assert.Equal(ConnectionState.Connected, stateMachine.State);
    }

    [Fact]
    public void LostConnectionCanBecomeDegradedThenWaitForRetry()
    {
        var stateMachine = new ConnectionStateMachine();
        stateMachine.StartConnecting();
        stateMachine.ConnectionSucceeded();

        stateMachine.ConnectionDegraded();
        Assert.Equal(ConnectionState.Degraded, stateMachine.State);

        stateMachine.ConnectionFailed();
        Assert.Equal(ConnectionState.WaitingToRetry, stateMachine.State);
    }

    [Fact]
    public void CanDisconnectFromAnyActiveState()
    {
        var stateMachine = new ConnectionStateMachine();

        stateMachine.StartConnecting();
        stateMachine.ConnectionDisconnected();
        Assert.Equal(ConnectionState.Disconnected, stateMachine.State);

        stateMachine.StartConnecting();
        stateMachine.ConnectionSucceeded();
        stateMachine.ConnectionDisconnected();
        Assert.Equal(ConnectionState.Disconnected, stateMachine.State);

        stateMachine.StartConnecting();
        stateMachine.ConnectionFailed();
        stateMachine.ConnectionDisconnected();
        Assert.Equal(ConnectionState.Disconnected, stateMachine.State);

        stateMachine.StartConnecting();
        stateMachine.ConnectionSucceeded();
        stateMachine.ConnectionDegraded();
        stateMachine.ConnectionDisconnected();
        Assert.Equal(ConnectionState.Disconnected, stateMachine.State);
    }

    [Fact]
    public void RejectsInvalidTransitionWithoutChangingState()
    {
        var stateMachine = new ConnectionStateMachine();

        var exception = Assert.Throws<InvalidOperationException>(stateMachine.ConnectionSucceeded);

        Assert.Contains("Disconnected", exception.Message);
        Assert.Contains("Connected", exception.Message);
        Assert.Equal(ConnectionState.Disconnected, stateMachine.State);
    }

    [Fact]
    public void RejectsStartingAnotherConnectionWhileAlreadyConnected()
    {
        var stateMachine = new ConnectionStateMachine();
        stateMachine.StartConnecting();
        stateMachine.ConnectionSucceeded();

        Assert.Throws<InvalidOperationException>(stateMachine.StartConnecting);
        Assert.Equal(ConnectionState.Connected, stateMachine.State);
    }
}
