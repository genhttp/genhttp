using System.Net;
using System.Net.Sockets;

using BoringServerConfig = global::Boring.ServerConfig;

namespace GenHTTP.Engine.Boring.Infrastructure;

/// <summary>The check that no other server serves the ports already, made before the listeners bind them.</summary>
public sealed partial class Server
{
    // How long a bound port is tried again before the start fails: the sockets of a server that just ended can outlive
    // its stop for a moment.
    private const int ProbeWaitMs = 1_000;

    // Boring's listeners set SO_REUSEPORT so the reactors can share a port, which would let them share it with another
    // server's listeners as well. A bind of the same address without it fails where one serves the port already.
    private static async ValueTask ProbePortsAsync(BoringServerConfig serverConfig)
    {
        var deadline = Environment.TickCount64 + ProbeWaitMs;

        var tcp = serverConfig.Tcp;

        await ProbePortAsync(tcp.Port, tcp.Address, serverConfig.DualStack, deadline);

        foreach (var port in tcp.ExtraPorts)
        {
            await ProbePortAsync(port, tcp.Address, serverConfig.DualStack, deadline);
        }
    }

    private static async ValueTask ProbePortAsync(ushort port, IPAddress? address, bool dualStack, long deadline)
    {
        // No address is every interface, of both families under DualStack, as Boring binds it.
        var endPoint = new IPEndPoint(address ?? (dualStack ? IPAddress.IPv6Any : IPAddress.Any), port);

        while (true)
        {
            try
            {
                Bind(endPoint, dualStack);
                return;
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.AddressAlreadyInUse && Environment.TickCount64 < deadline)
            {
                await Task.Delay(10);
            }
            catch (SocketException e)
            {
                throw new InvalidOperationException($"Failed to bind to {endPoint.Address} on TCP port {port}: {e.Message}", e);
            }
        }
    }

    // Binds and closes again a socket shaped as Boring shapes its listener, but for SO_REUSEPORT.
    private static void Bind(IPEndPoint endPoint, bool dualStack)
    {
        using var socket = new Socket(endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

        if (endPoint.AddressFamily == AddressFamily.InterNetworkV6)
        {
            socket.DualMode = dualStack || endPoint.Address.IsIPv4MappedToIPv6;
        }

        // .NET's Bind sets SO_REUSEADDR on a TCP socket, which gets past TIME_WAIT as the listeners do.
        socket.Bind(endPoint);
    }
}
