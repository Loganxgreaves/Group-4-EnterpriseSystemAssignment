using System.Net;
using System.Net.Sockets;

namespace SmartMeter.Integration.Tests.Support;

// Finds a port nobody is using, so tests never hard-code a port number
// and two tests running at the same time never fight over the same one.
public static class PortFinder
{
    public static int GetFreePort()
    {
        // Asking for port 0 makes the operating system pick a free one.
        TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
