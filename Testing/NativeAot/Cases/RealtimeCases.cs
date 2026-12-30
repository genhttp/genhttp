using System.Net.WebSockets;
using System.Text;

using GenHTTP.Api.Content;

using GenHTTP.Modules.Conversion.Serializers.Json;
using GenHTTP.Modules.ServerSentEvents;
using GenHTTP.Modules.Websockets;
using GenHTTP.Modules.Websockets.Protocol;

namespace GenHTTP.Testing.NativeAot.Cases;

internal static class RealtimeCases
{

    internal static void Register(Suite suite)
    {
        suite.Add("Server sent events", async engine =>
        {
            var app = EventSource.Create()
                                 .Serialization(App.JsonOptions())
                                 .Generator(async connection =>
                                 {
                                     await connection.DataAsync("text");
                                     await connection.DataAsync(42);
                                     await connection.DataAsync(new Book(1, "SPQR"), eventType: "book");
                                 });

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/", "data: text\n\ndata: 42\n\nevent: book\ndata: {\"id\":1,\"title\":\"SPQR\"}\n\n");
        });

        var format = new JsonFormat(App.JsonOptions());

        suite.Add("Websockets: functional", engine => EchoAsync(engine, Websocket.Functional()
                                                                                 .Serialization(format)
                                                                                 .OnMessage(EchoAsync)));

        suite.Add("Websockets: reactive", engine => EchoAsync(engine, Websocket.Reactive()
                                                                               .Serialization(format)
                                                                               .Handler<ReactiveEcho>()));

        suite.Add("Websockets: imperative", engine => EchoAsync(engine, Websocket.Imperative()
                                                                                 .Serialization(format)
                                                                                 .Handler<ImperativeEcho>()));
    }

    private static async Task EchoAsync(Api.Infrastructure.ServerEngine engine, IHandlerBuilder app)
    {
        await using var host = await TestHost.RunAsync(app, engine: engine);

        using var client = new ClientWebSocket();

        await client.ConnectAsync(new Uri($"ws://localhost:{host.Port}/"), CancellationToken.None);

        await client.SendAsync("""{"id":1,"title":"A"}"""u8.ToArray(), WebSocketMessageType.Text, true, CancellationToken.None);

        var buffer = new byte[1024];

        var result = await client.ReceiveAsync(buffer, CancellationToken.None);

        Check.Equal("""{"id":2,"title":"A"}""", Encoding.UTF8.GetString(buffer, 0, result.Count));

        await client.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
    }

    private static async ValueTask EchoAsync(ISocketConnection connection, IWebsocketFrame message)
    {
        var book = await message.ReadPayloadAsync<Book>();

        await connection.WritePayloadAsync(book with { Id = book.Id + 1 });
    }

    public sealed class ReactiveEcho : IReactiveHandler
    {

        public ValueTask OnMessage(IReactiveConnection connection, IWebsocketFrame message) => EchoAsync(connection, message);

    }

    public sealed class ImperativeEcho : IImperativeHandler
    {

        public async ValueTask HandleAsync(IImperativeConnection connection)
        {
            while (true)
            {
                var frame = await connection.ReadFrameAsync();

                if (frame.Type == FrameType.Close)
                {
                    await connection.CloseAsync();
                    return;
                }

                await EchoAsync(connection, frame);
            }
        }

    }

}
