using System.Buffers;
using System.IO.Pipelines;

using GenHTTP.Api.Protocol;

namespace GenHTTP.Modules.ReverseProxy.Websocket;

public sealed class WebsocketTunnelContent : IResponseContent
{
    private readonly DuplexPipe _upstreamPipe;

    private readonly RawWebsocketConnection _rawWebsocketConnection;

    private readonly IRequest? _request;

    #region Get-/Setters

    public ulong? Length => null!;

    public ContentType? Type => null;

    public ReadOnlyMemory<byte>? Encoding => null;

    #endregion

    #region Initialization

    /// <summary>
    /// Creates a tunnel that relays data between the client and the upstream.
    /// </summary>
    /// <param name="request">The request to be upgraded, used to read the data sent by the client</param>
    /// <param name="rawWebsocketConnection">The upgraded connection to the upstream</param>
    public WebsocketTunnelContent(IRequest request, RawWebsocketConnection rawWebsocketConnection)
    {
        _request = request;

        _rawWebsocketConnection = rawWebsocketConnection;
        _upstreamPipe = _rawWebsocketConnection.Pipe!;
    }

    /// <summary>
    /// Creates a tunnel that reads the data sent by the client from the response stream.
    /// </summary>
    /// <param name="rawWebsocketConnection">The upgraded connection to the upstream</param>
    /// <remarks>
    /// Not supported by all engines, as the response stream might be write-only. Pass the
    /// request to be independent of the engine.
    /// </remarks>
    [Obsolete("Please use the constructor accepting the request instead")]
    public WebsocketTunnelContent(RawWebsocketConnection rawWebsocketConnection)
    {
        _rawWebsocketConnection = rawWebsocketConnection;
        _upstreamPipe = _rawWebsocketConnection.Pipe!;
    }

    #endregion

    #region Functionality

    public ValueTask<ulong?> CalculateChecksumAsync() => ValueTask.FromResult<ulong?>(null);

    public ValueTask WriteAsync(IResponseSink sink) => WriteAsync(sink.Stream, 0);

    public async ValueTask WriteAsync(Stream target, uint bufferSize)
    {
        await target.FlushAsync();

        const int rxMaxBufferSize = 4096 * 4;
        const int txMaxBufferSize = 4096 * 4;

        var downstreamPipe = new DuplexPipe(_request?.Upgrade() ?? PipeReader.Create(target,
                new StreamPipeReaderOptions(
                    MemoryPool<byte>.Shared,
                    leaveOpen: true,
                    bufferSize: rxMaxBufferSize,
                    minimumReadSize: Math.Min( rxMaxBufferSize / 4 , 1024 ))),
            PipeWriter.Create(target,
                new StreamPipeWriterOptions(
                    MemoryPool<byte>.Shared,
                    leaveOpen: true,
                    minimumBufferSize: txMaxBufferSize)));

        var upstreamHandlerTask =  UpstreamHandler(_upstreamPipe.Input, downstreamPipe.Output);
        var downstreamHandlerTask = DownstreamHandler(_upstreamPipe.Output, downstreamPipe.Input);

        try
        {
            // If either direction throws, Task.WhenAll will throw
            await Task.WhenAll(upstreamHandlerTask, downstreamHandlerTask);
        }
        finally
        {
            // Always run, even if Task.WhenAll threw

            // Complete downstream pipe (both ends)
            await downstreamPipe.Input.CompleteAsync();
            await downstreamPipe.Output.CompleteAsync();

            // Dispose websocket connection – this will complete the upstream pipe
            await _rawWebsocketConnection.DisposeAsync();
        }
    }

    // Pure delegates
    private static readonly Func<PipeReader, PipeWriter, Task> UpstreamHandler =
        (upstreamReader, downstreamWriter) => upstreamReader.CopyToAsync(downstreamWriter);

    private static readonly Func<PipeWriter, PipeReader, Task> DownstreamHandler =
        (upstreamWriter, downstreamReader) => downstreamReader.CopyToAsync(upstreamWriter);

    #endregion

}
