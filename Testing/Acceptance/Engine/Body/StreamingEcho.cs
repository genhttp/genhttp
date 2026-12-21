using System.Net;
using System.Net.Sockets;
using System.Text;

using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.IO;

namespace GenHTTP.Testing.Acceptance.Engine.Body;

/// <summary>
/// Streams the request body straight back as the response, as an echo service does: the response
/// is written while the body is still being read, and the length of neither is known up front.
/// </summary>
internal sealed class StreamingEchoHandler : IHandler
{

    public ValueTask PrepareAsync(IServer server) => ValueTask.CompletedTask;

    public ValueTask<IResponse?> HandleAsync(IRequest request)
    {
        var body = request.GetBody();

        if (body == null)
        {
            return new(request.Respond().Status(ResponseStatus.BadRequest).Build());
        }

        return new(request.Respond()
                          .Content(body.AsStream(), ContentType.ApplicationOctetStream)
                          .Build());
    }

}

/// <summary>
/// Sends the payload in writes of the given sizes, each flushed on its own, so that every write
/// travels as a chunk (or data frame) of its own. Declares its length only if asked to.
/// </summary>
internal sealed class UnevenContent(byte[] payload, int[] sizes, bool declareLength = false) : HttpContent
{

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        var offset = 0;
        var i = 0;

        while (offset < payload.Length)
        {
            var size = Math.Min(sizes[i++ % sizes.Length], payload.Length - offset);

            await stream.WriteAsync(payload.AsMemory(offset, size));
            await stream.FlushAsync();

            offset += size;
        }
    }

    protected override bool TryComputeLength(out long length)
    {
        length = payload.Length;
        return declareLength;
    }

}

/// <summary>
/// An HTTP/1.1 client that reads the response while it is still sending the request, as a streaming
/// client does. HttpClient sends the whole request before it reads the response body, so an echo
/// larger than the socket buffers would stall it.
/// </summary>
internal static class DuplexClient
{

    /// <summary>
    /// Posts the payload as a chunked body, one chunk per write of the given sizes, and returns the
    /// raw response once the server has closed the connection.
    /// </summary>
    internal static async Task<DuplexResponse> PostChunkedAsync(int port, byte[] payload, int[] sizes)
    {
        using var client = new TcpClient();

        await client.ConnectAsync(IPAddress.Loopback, port);

        var stream = client.GetStream();

        using var timeout = new CancellationTokenSource(Constants.ClientTimeout);

        var sending = SendAsync(stream, payload, sizes, timeout.Token);

        using var received = new MemoryStream();

        await stream.CopyToAsync(received, timeout.Token);

        await sending;

        return DuplexResponse.Parse(received.ToArray());
    }

    private static async Task SendAsync(NetworkStream stream, byte[] payload, int[] sizes, CancellationToken cancellationToken)
    {
        await stream.WriteAsync("POST / HTTP/1.1\r\nHost: localhost\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n"u8.ToArray(), cancellationToken);

        var offset = 0;
        var i = 0;

        while (offset < payload.Length)
        {
            var size = Math.Min(sizes[i++ % sizes.Length], payload.Length - offset);

            await stream.WriteAsync(Encoding.ASCII.GetBytes($"{size:X}\r\n"), cancellationToken);
            await stream.WriteAsync(payload.AsMemory(offset, size), cancellationToken);
            await stream.WriteAsync("\r\n"u8.ToArray(), cancellationToken);

            offset += size;
        }

        await stream.WriteAsync("0\r\n\r\n"u8.ToArray(), cancellationToken);
    }

}

/// <summary>
/// The status line and the decoded body of a raw HTTP/1.1 response.
/// </summary>
internal sealed record DuplexResponse(string StatusLine, byte[] Body)
{

    internal static DuplexResponse Parse(byte[] raw)
    {
        var headerEnd = raw.AsSpan().IndexOf("\r\n\r\n"u8);

        Assert.IsGreaterThanOrEqualTo(0, headerEnd, "The response has no header section");

        var lines = Encoding.ASCII.GetString(raw, 0, headerEnd).Split("\r\n");

        var body = raw.AsSpan(headerEnd + 4);

        var chunked = lines.Any(l => l.StartsWith("Transfer-Encoding:", StringComparison.OrdinalIgnoreCase)
                                     && l.Contains("chunked", StringComparison.OrdinalIgnoreCase));

        return new(lines[0], chunked ? Dechunk(body) : body.ToArray());
    }

    private static byte[] Dechunk(ReadOnlySpan<byte> body)
    {
        using var result = new MemoryStream();

        while (true)
        {
            var lineEnd = body.IndexOf("\r\n"u8);

            var sizeField = Encoding.ASCII.GetString(body[..lineEnd]).Split(';')[0];

            var size = Convert.ToInt32(sizeField, 16);

            if (size == 0)
            {
                return result.ToArray();
            }

            result.Write(body.Slice(lineEnd + 2, size));

            body = body[(lineEnd + 2 + size + 2)..];
        }
    }

}
