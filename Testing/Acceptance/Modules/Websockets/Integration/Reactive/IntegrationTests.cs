using System.Buffers.Binary;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Conversion.Serializers.Json;
using GenHTTP.Modules.Websockets;
using GenHTTP.Modules.Websockets.Protocol;
using GenHTTP.Testing.Acceptance.Modules.Websockets.RawClient;

using GenHTTP.Testing.Acceptance.Utilities;

namespace GenHTTP.Testing.Acceptance.Modules.Websockets.Integration.Reactive;

[TestClass]
public sealed class IntegrationTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestServerReactive(ServerEngine engine)
    {
        var websocket = GenHTTP.Modules.Websockets.Websocket.Reactive()
                               .HandleContinuationFramesManually()
                               .Handler(new ReactiveHandler());

        Chain.Works(websocket);

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await Client.Execute(host.Port);
    }


    [TestMethod]
    [MultiEngineTest]
    public async Task TestSerialization(ServerEngine engine)
    {
        var websocket = GenHTTP.Modules.Websockets.Websocket.Reactive()
                               .Serialization(new JsonFormat())
                               .Handler(new ReactiveHandlerSerialized());

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await Client.ExecuteSerialized(host.Port);
    }

    // Automatic segmented handling
    [TestMethod]
    [MultiEngineTest]
    public async Task TestServerReactiveSegmented(ServerEngine engine)
    {
        var websocket = GenHTTP.Modules.Websockets.Websocket.Reactive()
            .Handler(new ReactiveHandler());

        Chain.Works(websocket);

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await Client.ExecuteSegmented(host.Port);
    }

    // Automatic segmented handling
    // Plus TCP fragmentation
    [TestMethod]
    [MultiEngineTest]
    public async Task TestServerReactiveFragmented(ServerEngine engine)
    {
        var websocket = GenHTTP.Modules.Websockets.Websocket.Reactive()
            .Handler(new ReactiveHandlerFragmented());

        Chain.Works(websocket);

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await Client.ExecuteFragmented("127.0.0.1", host.Port);
    }

    // Automatic segmented handling
    // Plus TCP fragmentation
    // Plus segmented message
    [TestMethod]
    [MultiEngineTest]
    public async Task TestServerReactiveFragmentedSegmented(ServerEngine engine)
    {
        var websocket = GenHTTP.Modules.Websockets.Websocket.Reactive()
            .Handler(new ReactiveHandlerFragmented());

        Chain.Works(websocket);

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await Client.ExecuteFragmentedWithContinuationFrames("127.0.0.1", host.Port);
    }

    // Automatic segmented handling
    // Plus TCP fragmentation
    // Plus segmented message
    // No allocations
    [TestMethod]
    [MultiEngineTest]
    public async Task TestServerReactiveFragmentedSegmentedNoAllocations(ServerEngine engine)
    {
        var websocket = GenHTTP.Modules.Websockets.Websocket.Reactive()
            .DoNotAllocateFrameData()
            .Handler(new ReactiveHandlerFragmented());

        Chain.Works(websocket);

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await Client.ExecuteFragmentedWithContinuationFrames("127.0.0.1", host.Port);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestDefaultsOfMinimalHandler(ServerEngine engine)
    {
        var websocket = GenHTTP.Modules.Websockets.Websocket.Reactive()
                               .HandleContinuationFramesManually()
                               .Handler<MinimalHandler>();

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await using var client = new RawWebSocketClient();
        await client.ConnectAsync("127.0.0.1", host.Port);

        // messages the handler is not interested in are ignored ...
        await SendAsync(client, "text"u8.ToArray(), 0x1, fin: false);
        await SendAsync(client, "continued"u8.ToArray(), 0x0);
        await SendAsync(client, [1, 2, 3], 0x2);

        // ... pings are answered ...
        await SendAsync(client, "ping"u8.ToArray(), 0x9);

        var (pong, _, payload) = await client.ReceiveFrameAsync();

        Assert.AreEqual((byte)0xA, pong);
        CollectionAssert.AreEqual("ping"u8.ToArray(), payload);

        // ... and invalid frames end the connection
        await SendAsync(client, [], 0x3);

        var (close, _, _) = await client.ReceiveFrameAsync();

        Assert.AreEqual((byte)0x8, close);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestClientIsToldWhyItsMessageIsRefused(ServerEngine engine)
    {
        var websocket = GenHTTP.Modules.Websockets.Websocket.Reactive()
                               .MaxFrameSize(1024)
                               .Handler(new ErrorReportingHandler());

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        Assert.AreEqual(1009, await GetCloseStatusAsync(host, new byte[2048], 0x2));
        Assert.AreEqual(1007, await GetCloseStatusAsync(host, [0xC3, 0x28], 0x1));
        Assert.AreEqual(1002, await GetCloseStatusAsync(host, [], 0x3));
    }

    private static async Task<int> GetCloseStatusAsync(TestHost host, byte[] payload, byte opcode)
    {
        await using var client = new RawWebSocketClient();
        await client.ConnectAsync("127.0.0.1", host.Port);

        await SendAsync(client, payload, opcode);

        var (close, _, reason) = await client.ReceiveFrameAsync();

        Assert.AreEqual((byte)0x8, close);

        return BinaryPrimitives.ReadUInt16BigEndian(reason);
    }

    private static Task SendAsync(RawWebSocketClient client, byte[] payload, byte opcode, bool fin = true)
    {
        var frame = RawWebSocketClient.BuildClientFrame(payload, opcode, fin);

        return client.SendRawInChunksAsync(frame, frame.Length);
    }

    public class MinimalHandler : IReactiveHandler;

    public class ErrorReportingHandler : IReactiveHandler
    {

        public async ValueTask<bool> OnError(IReactiveConnection connection, FrameError error)
        {
            if (error.CloseStatus != null)
            {
                await connection.CloseAsync(error.Message, error.CloseStatus.Value);
            }

            return true;
        }

        public ValueTask OnClose(IReactiveConnection connection, IWebsocketFrame message) => ValueTask.CompletedTask;

    }

    public class ReactiveHandler : IReactiveHandler
    {

        public async ValueTask OnConnected(IReactiveConnection connection) => await connection.PingAsync();

        public async ValueTask OnMessage(IReactiveConnection connection, IWebsocketFrame message) => await connection.WriteAsync(message.Data);

        public async ValueTask OnContinue(IReactiveConnection connection, IWebsocketFrame message) => await connection.WriteAsync(message.Data);

        public async ValueTask OnPing(IReactiveConnection connection, IWebsocketFrame message) => await connection.PongAsync(message.Data);

        public async ValueTask OnClose(IReactiveConnection connection, IWebsocketFrame message) => await connection.CloseAsync();

        public ValueTask<bool> OnError(IReactiveConnection connection, FrameError error)
        {
            Console.WriteLine($"{error.ErrorType}: {error.Message}");
            return ValueTask.FromResult(false);
        }

    }

    public class ReactiveHandlerFragmented : IReactiveHandler
    {

        public ValueTask OnConnected(IReactiveConnection connection) => ValueTask.CompletedTask;

        public async ValueTask OnMessage(IReactiveConnection connection, IWebsocketFrame message) => await connection.WriteAsync(message.Data);

        public async ValueTask OnContinue(IReactiveConnection connection, IWebsocketFrame message) => await connection.WriteAsync(message.Data);

        public async ValueTask OnPing(IReactiveConnection connection, IWebsocketFrame message) => await connection.PongAsync(message.Data);

        public async ValueTask OnClose(IReactiveConnection connection, IWebsocketFrame message) => await connection.CloseAsync();

        public ValueTask<bool> OnError(IReactiveConnection connection, FrameError error)
        {
            Console.WriteLine($"{error.ErrorType}: {error.Message}");
            return ValueTask.FromResult(false);
        }

    }

    public class ReactiveHandlerSerialized : IReactiveHandler
    {

        public async ValueTask OnMessage(IReactiveConnection connection, IWebsocketFrame message)
        {
            var thing = await message.ReadPayloadAsync<Client.SerializedThing>();
            await connection.WritePayloadAsync(thing);
        }

    }

}
