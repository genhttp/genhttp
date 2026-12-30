using System.Buffers;

using GenHTTP.Api.Protocol;

using GenHTTP.Modules.IO.Streaming;

namespace GenHTTP.Modules.NetWasm.Provider;

internal sealed class FunctionContent(HttpResponseMessage response) : IResponseContent, IDisposable
{
    private static readonly TimeSpan KeepAliveInterval = TimeSpan.FromSeconds(30);

    #region Get-/Setters

    public ulong? Length => (ulong?)response.Content.Headers.ContentLength;

    public ContentType? Type
    {
        get
        {
            var type = response.Content.Headers.ContentType;

            return (type != null) ? new(type.ToString()) : null;
        }
    }

    public ReadOnlyMemory<byte>? Encoding => null;

    #endregion

    #region Functionality

    public ValueTask<ulong?> CalculateChecksumAsync() => new();

    public async ValueTask WriteAsync(IResponseSink sink)
    {
        await using var source = await response.Content.ReadAsStreamAsync();

        if (response.Content.Headers.ContentType?.MediaType == "application/x-ndjson")
        {
            await StreamAsync(source, sink);
        }
        else
        {
            await source.WriteAsync(sink);
        }
    }

    /// <summary>
    /// Sends an empty line if there is nothing to send, so clients that
    /// are gone get noticed and proxies do not close the connection.
    /// </summary>
    private static async ValueTask StreamAsync(Stream source, IResponseSink sink)
    {
        var buffer = new byte[8192];

        while (true)
        {
            var pending = source.ReadAsync(buffer).AsTask();

            while (await Task.WhenAny(pending, Task.Delay(KeepAliveInterval)) != pending)
            {
                sink.Writer.Write("\n"u8);

                await sink.FlushAsync();
            }

            var read = await pending;

            if (read == 0)
            {
                return;
            }

            sink.Writer.Write(buffer.AsSpan(0, read));

            await sink.FlushAsync();
        }
    }

    public void Dispose() => response.Dispose();

    #endregion

}
