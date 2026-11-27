using Microsoft.Extensions.Logging.Abstractions;
using SmartMeter.Server;
using SmartMeter.Server.Configuration;
using SmartMeter.Server.Messaging;
using SmartMeter.Server.Transport;

namespace SmartMeter.Integration.Tests.Support;

// Starts the real server on a free port for one test, and stops it afterwards.
// Always create it with "await using", so the server is stopped even if the test fails:
//
//     await using ServerHarness server = await ServerHarness.StartAsync();
//
public sealed class ServerHarness : IAsyncDisposable
{
    private readonly ServerComposition _composition;
    private bool _stopped;

    private ServerHarness(ServerComposition composition, int port)
    {
        _composition = composition;
        Port = port;
    }

    public string Host
    {
        get { return "127.0.0.1"; }
    }

    public int Port { get; }

    public MeterSessionTracker Sessions
    {
        get { return _composition.Sessions; }
    }

    // What the server uses to send bills, errors and grid alerts to meters.
    public IMeterPublisher Publisher
    {
        get { return _composition.Publisher; }
    }

    public bool IsRunning
    {
        get { return _composition.Broker.IsRunning; }
    }

    public static Task<ServerHarness> StartAsync()
    {
        return StartAsync(new List<IInboundHandler>());
    }

    public static async Task<ServerHarness> StartAsync(List<IInboundHandler> handlers)
    {
        // Another program could grab the free port before the server does,
        // so try a few different ports before giving up.
        Exception? lastError = null;

        for (int attempt = 1; attempt <= 3; attempt++)
        {
            int port = PortFinder.GetFreePort();
            ServerConfiguration configuration = new ServerConfiguration
            {
                Server = new ServerOptions { BindAddress = "127.0.0.1", Port = port },
                Meters = TestMeters.Credentials(),
            };

            ServerComposition composition = ServerComposition.Create(configuration, handlers, NullLoggerFactory.Instance);

            try
            {
                await composition.StartAsync(CancellationToken.None);
                return new ServerHarness(composition, port);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                lastError = error;
                await composition.DisposeAsync();
            }
        }

        throw new InvalidOperationException("Could not start the test server after 3 tries.", lastError);
    }

    public async Task StopAsync()
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        await _composition.StopAsync(CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        await _composition.DisposeAsync();
    }

    public Task WaitForSessionCountAsync(int count)
    {
        return Wait.UntilAsync(() => Sessions.ConnectedCount == count, count + " connected meter(s)");
    }
}
