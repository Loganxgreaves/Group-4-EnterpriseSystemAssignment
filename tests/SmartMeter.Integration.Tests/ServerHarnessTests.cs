using System.Net;
using System.Net.Sockets;
using SmartMeter.Integration.Tests.Support;
using Xunit;

namespace SmartMeter.Integration.Tests;

// Checks the test server helper itself: it starts, lets meters in, and always cleans up after itself.
public class ServerHarnessTests
{
    [Fact]
    public async Task StartsAServerThatAMeterCanConnectTo()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();
        using RawMqttClient meter = new RawMqttClient();

        bool accepted = await meter.TryConnectAsync(server.Port, "MTR-0001", TestMeters.KeyFor("MTR-0001"));

        Assert.True(accepted);
        await server.WaitForSessionCountAsync(1);
    }

    [Fact]
    public async Task StoppingTheServerFreesItsPort()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();

        await server.StopAsync();

        Assert.False(server.IsRunning);
        TcpListener listener = new TcpListener(IPAddress.Loopback, server.Port);
        listener.Start();
        listener.Stop();
    }

    [Fact]
    public async Task DisposingTheHarnessStopsTheServer()
    {
        int port;
        await using (ServerHarness server = await ServerHarness.StartAsync())
        {
            port = server.Port;
            Assert.True(server.IsRunning);
        }

        // If the server was left running, this would fail because the port is still taken.
        TcpListener listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        listener.Stop();
    }

    [Fact]
    public async Task TwoServersCanRunAtTheSameTimeOnDifferentPorts()
    {
        await using ServerHarness first = await ServerHarness.StartAsync();
        await using ServerHarness second = await ServerHarness.StartAsync();

        Assert.NotEqual(first.Port, second.Port);
        Assert.True(first.IsRunning);
        Assert.True(second.IsRunning);
    }

    [Fact]
    public void FreePortFinderGivesAPortThatCanBeUsed()
    {
        int port = PortFinder.GetFreePort();

        Assert.InRange(port, 1, 65535);
        TcpListener listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        listener.Stop();
    }
}
