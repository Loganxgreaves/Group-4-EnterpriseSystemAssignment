using System.Net;
using System.Net.Sockets;

namespace SmartMeter.Integration.Tests.Support;

// A pretend server that accepts connections but never says anything back.
// It is used to test what a meter does when the network goes quiet.
public sealed class SilentServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly List<TcpClient> _acceptedClients = new List<TcpClient>();
    private readonly object _lock = new object();
    private readonly CancellationTokenSource _stop = new CancellationTokenSource();
    private readonly Task _acceptLoop;

    public SilentServer()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptLoop = AcceptConnectionsAsync();
    }

    public int Port { get; }

    public int AcceptedCount
    {
        get { lock (_lock) { return _acceptedClients.Count; } }
    }

    private async Task AcceptConnectionsAsync()
    {
        try
        {
            while (_stop.IsCancellationRequested == false)
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(_stop.Token);

                // Keep hold of the connection but never read from it or write to it.
                lock (_lock)
                {
                    _acceptedClients.Add(client);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal when the test finishes.
        }
        catch (SocketException)
        {
            // Normal when the listener is stopped.
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _acceptLoop;

        lock (_lock)
        {
            foreach (TcpClient client in _acceptedClients)
            {
                client.Dispose();
            }

            _acceptedClients.Clear();
        }

        _stop.Dispose();
    }
}
