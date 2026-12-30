using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Websockets.Protocol;
using GenHTTP.Modules.Websockets.Provider;

namespace GenHTTP.Modules.Websockets.Reactive;

public sealed class ReactiveWebsocketContent(IReactiveHandler handler, IRequest request, ConnectionSettings settings) : IResponseContent
{

    public ulong? Length => null;

    public ContentType? Type => null;

    public ReadOnlyMemory<byte>? Encoding => null;

    public ValueTask<ulong?> CalculateChecksumAsync() => ValueTask.FromResult<ulong?>(null);

    public async ValueTask WriteAsync(IResponseSink sink)
    {
        await sink.Stream.FlushAsync();

        var connection = new WebsocketConnection(request, sink, settings);

        await using (connection)
        {
            await HandleAsync(connection);
        }

        connection.ThrowIfAborted();
    }

    private async ValueTask HandleAsync(WebsocketConnection connection)
    {
        connection.KeepAlive(expectPong: true);

        await handler.OnConnected(connection);

        while (request.Server.Running)
        {
            IWebsocketFrame frame;

            try
            {
                frame = await connection.ReadFrameAsync(); // Ensures a frame is read
            }
            catch (IOException)
            {
                connection.Abort();
                continue;
            }

            if (frame.IsError(out var error))
            {
                if (await handler.OnError(connection, error))
                {
                    await handler.OnClose(connection, frame);
                    break;
                }

                continue;
            }

            if (frame.Type == FrameType.Close)
            {
                await handler.OnClose(connection, frame);
                break;
            }

            try
            {
                await DispatchAsync(connection, frame);
            }
            catch (Exception e) when ((e is OperationCanceledException or ConnectionClosedException) && connection.Aborted.IsCancellationRequested)
            {
                // the client is gone, which is reported by the next read
            }
        }
    }

    private ValueTask DispatchAsync(WebsocketConnection connection, IWebsocketFrame frame) => frame.Type switch
    {
        FrameType.Text => handler.OnMessage(connection, frame),
        FrameType.Ping => handler.OnPing(connection, frame),
        FrameType.Pong => handler.OnPong(connection, frame),
        FrameType.Continue => handler.OnContinue(connection, frame),
        FrameType.Binary => handler.OnBinary(connection, frame),
        _ => ValueTask.CompletedTask
    };

}
