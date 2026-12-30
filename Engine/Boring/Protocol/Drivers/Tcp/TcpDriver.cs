using System.IO.Pipelines;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Authentication;

using GenHTTP.Api.Infrastructure;

using GenHTTP.Engine.Boring.Infrastructure.Endpoints;

using global::Boring.Tls;

using BoringConnection = global::Boring.TcpConnection;
using BoringDualPipe = global::Boring.TcpConnectionDualPipe;

namespace GenHTTP.Engine.Boring.Protocol.Drivers.Tcp;

/// <summary>Takes an accepted TCP connection through TLS where its port has it, then serves HTTP/1.1 on it.</summary>
internal static partial class TcpDriver
{
    // The peer's sockaddr, which Boring does not surface itself.
    [LibraryImport("libc", EntryPoint = "getpeername")]
    private static partial int GetPeerName(int sockfd, [Out] byte[] addr, ref int addrlen);

    // Serves one connection for its whole life. Boring ends it once this returns.
    internal static async Task HandleAsync(IServer server, IEndPoint endPoint, BoringConnection conn, TlsService? tls)
    {
        IDuplexPipe pipe;

        PeerCertificate? peer = null;

        try
        {
            if (tls != null)
            {
                (pipe, peer) = await AcceptTlsAsync(conn, tls, endPoint as SecureEndPoint);
            }
            else
            {
                pipe = new BoringDualPipe(conn);
            }
        }
        catch (Exception e) when (e is IOException or AuthenticationException or ObjectDisposedException)
        {
            // A handshake that failed, a refusal or a stop; a validator that throws goes on to the server's error log.
            ClientAuthentication.LogFailure(server, e);
            return;
        }

        // The connection's hold on the certificate, which each request of it takes as well: the last to let go disposes it.
        using var certificate = peer;

        var remoteAddress = GetPeerAddress(conn.ClientFd);

        await Http1Driver.RunAsync(server, endPoint, pipe, remoteAddress, certificate?.Certificate);
    }

    // Runs the handshake and lets the application have its say on the peer, whose certificate every request of the
    // connection is given.
    private static async ValueTask<(IDuplexPipe Pipe, PeerCertificate? Peer)> AcceptTlsAsync(BoringConnection conn, TlsService service,
        SecureEndPoint? endPoint)
    {
        var session = await service.AcceptAsync(conn);

        PeerCertificate? peer = null;

        try
        {
            peer = ClientAuthentication.Admit(endPoint, session.PeerCertificateDer);

            return (new TlsConnectionDualPipe(conn, session), peer);
        }
        catch
        {
            // Refused, or the validator threw: nothing else frees the session.
            peer?.Dispose();
            session.Dispose();
            throw;
        }
    }

    // Completes both halves of the pipe. Completing the output ends the writing: cleanly with a close_notify over TLS, or
    // after a fault with the FIN alone, so a cut answer never looks whole.
    internal static async ValueTask CloseAsync(IDuplexPipe pipe, Exception? fault = null)
    {
        await pipe.Input.CompleteAsync();
        await pipe.Output.CompleteAsync(fault);

        if (pipe is IAsyncDisposable disposable)
        {
            await disposable.DisposeAsync();
        }
    }

    // The peer's address straight from the socket, since Boring exposes the descriptor but not the address.
    private static IPAddress? GetPeerAddress(int fd)
    {
        var addr = new byte[128]; // sockaddr_storage
        var len = addr.Length;

        if (GetPeerName(fd, addr, ref len) != 0)
        {
            return null;
        }

        var family = addr[0] | (addr[1] << 8);

        return family switch
        {
            2  => new IPAddress(addr[4..8]),   // AF_INET  -> sin_addr
            10 => new IPAddress(addr[8..24]),  // AF_INET6 -> sin6_addr
            _  => null,
        };
    }
}
