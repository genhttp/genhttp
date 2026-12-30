using System.Net;
using System.Net.WebSockets;

using GenHTTP.Api.Infrastructure;

using GenHTTP.Engine.Ioxide;

using GenHTTP.Modules.Websockets;
using GenHTTP.Modules.Websockets.Protocol;

using GenHTTP.Testing.Acceptance.Engine.Ioxide;
using GenHTTP.Testing.Acceptance.Modules.Websockets.RawClient;
using GenHTTP.Testing.Acceptance.Utilities;

using Host = GenHTTP.Engine.Ioxide.Host;
using Ws = GenHTTP.Modules.Websockets.Websocket;

namespace GenHTTP.Testing.Acceptance.Modules.Websockets;

[TestClass]
public sealed class KeepAliveTests
{
    private const byte Ping = 0x9;

    private static readonly TimeSpan SeveralBeats = TimeSpan.FromSeconds(2);

    #region Tests

    [TestMethod]
    [MultiEngineTest]
    public async Task TestIdleClientStaysConnected(ServerEngine engine)
    {
        using var heartbeat = new FastHeartbeat();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var pong = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var websocket = Ws.Functional()
                          .OnPong((_, _) =>
                          {
                              pong.TrySetResult();
                              return ValueTask.CompletedTask;
                          })
                          .OnMessage((connection, message) => connection.WriteAsync(message.Data));

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        using var client = new ClientWebSocket();

        await client.ConnectAsync(new Uri($"ws://localhost:{host.Port}"), cts.Token);

        // the client only answers pings while it is reading
        var buffer = new byte[16];
        var receiving = client.ReceiveAsync(buffer, cts.Token);

        await pong.Task.WaitAsync(cts.Token);
        await Task.Delay(SeveralBeats, cts.Token);

        await client.SendAsync("still here"u8.ToArray(), WebSocketMessageType.Text, true, cts.Token);

        Assert.AreEqual(10, (await receiving).Count);

        await client.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", cts.Token);

        await heartbeat.WaitUntilUnusedAsync(cts.Token);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestSilentClientIsClosed(ServerEngine engine)
    {
        using var heartbeat = new FastHeartbeat();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var background = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var websocket = Ws.Functional()
                          .OnConnected(connection =>
                          {
                              connection.Aborted.Register(background.SetResult);
                              return ValueTask.CompletedTask;
                          })
                          .OnClose(async (connection, _) =>
                          {
                              await connection.CloseAsync();
                              closed.SetResult();
                          });

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        // does not answer pings
        await using var client = new RawWebSocketClient();

        await client.ConnectAsync("127.0.0.1", host.Port, cts.Token);

        Assert.AreEqual(Ping, (await client.ReceiveFrameAsync(cts.Token)).Opcode);

        await background.Task.WaitAsync(cts.Token);
        await closed.Task.WaitAsync(cts.Token);

        await heartbeat.WaitUntilUnusedAsync(cts.Token);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestHandlerIsNotifiedIfConnectionIsLost(ServerEngine engine)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var websocket = Ws.Functional()
                          .OnMessage((connection, message) => connection.WriteAsync(message.Data))
                          .OnClose(async (connection, _) =>
                          {
                              await connection.CloseAsync();
                              closed.SetResult();
                          });

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await using var client = new RawWebSocketClient();

        await client.ConnectAsync("127.0.0.1", host.Port, cts.Token);

        await client.SendTextInTcpChunksAsync("hi", 64, cts.Token);

        Assert.AreEqual("hi", await client.ReceiveTextFrameAsync(cts.Token));

        client.Reset();

        await closed.Task.WaitAsync(cts.Token);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestStalledBroadcastIsReleased(ServerEngine engine)
    {
        using var heartbeat = new FastHeartbeat();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var broadcast = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var websocket = Ws.Functional()
                          .OnConnected(connection =>
                          {
                              _ = Task.Run(async () =>
                              {
                                  try
                                  {
                                      while (true)
                                      {
                                          await connection.WriteAsync(new byte[1024 * 1024]);
                                      }
                                  }
                                  catch
                                  {
                                      broadcast.SetResult();
                                  }
                              });

                              return ValueTask.CompletedTask;
                          });

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await using var client = new RawWebSocketClient();

        await client.ConnectAsync("127.0.0.1", host.Port, cts.Token);

        await broadcast.Task.WaitAsync(cts.Token);
        await heartbeat.WaitUntilUnusedAsync(cts.Token);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestHandlerStuckOnStalledClientIsNotified(ServerEngine engine)
    {
        using var heartbeat = new FastHeartbeat();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var websocket = Ws.Functional()
                          .OnMessage(async (connection, _) =>
                          {
                              while (true)
                              {
                                  await connection.WriteAsync(new byte[1024 * 1024]);
                              }
                          })
                          .OnClose((_, _) =>
                          {
                              closed.SetResult();
                              return ValueTask.CompletedTask;
                          });

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await using var client = new RawWebSocketClient();

        await client.ConnectAsync("127.0.0.1", host.Port, cts.Token);

        await client.SendTextInTcpChunksAsync("go", 64, cts.Token);

        await closed.Task.WaitAsync(cts.Token);
        await heartbeat.WaitUntilUnusedAsync(cts.Token);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestStalledBroadcastDoesNotOutliveTheHandler(ServerEngine engine)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var broadcast = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var websocket = Ws.Functional()
                          .OnConnected(connection =>
                          {
                              _ = Task.Run(async () =>
                              {
                                  try
                                  {
                                      while (true)
                                      {
                                          await connection.WriteAsync(new byte[1024 * 1024], token: cts.Token);
                                      }
                                  }
                                  catch
                                  {
                                      broadcast.SetResult();
                                  }
                              });

                              return ValueTask.CompletedTask;
                          })
                          .OnClose((_, _) => ValueTask.CompletedTask);

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await using var client = new RawWebSocketClient();

        await client.ConnectAsync("127.0.0.1", host.Port, cts.Token);

        // says goodbye without ever reading what the server sends
        await Task.Delay(500, cts.Token);
        await client.SendRawInChunksAsync(RawWebSocketClient.BuildClientFrame([], 0x8, true), 64, cts.Token);

        await broadcast.Task.WaitAsync(TimeSpan.FromSeconds(12));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestBusyHandlerDoesNotLoseItsClient(ServerEngine engine)
    {
        using var heartbeat = new FastHeartbeat();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var websocket = Ws.Functional()
                          .OnMessage(async (connection, message) =>
                          {
                              await Task.Delay(SeveralBeats);
                              await connection.WriteAsync(message.Data);
                          });

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        using var client = new ClientWebSocket();

        await client.ConnectAsync(new Uri($"ws://localhost:{host.Port}"), cts.Token);

        for (var i = 0; i < 2; i++)
        {
            await client.SendAsync("work"u8.ToArray(), WebSocketMessageType.Text, true, cts.Token);

            Assert.AreEqual(4, (await client.ReceiveAsync(new byte[16], cts.Token)).Count);
        }
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestPushOnlyHandlerNoticesThatClientIsGone(ServerEngine engine)
    {
        using var heartbeat = new FastHeartbeat();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var handler = new PushOnlyHandler();

        await using var host = await TestHost.RunAsync(Ws.Imperative().Handler(handler), engine: engine);

        await using (var client = new RawWebSocketClient())
        {
            await client.ConnectAsync("127.0.0.1", host.Port, cts.Token);

            // the handler does not read, so the missing pongs are no reason to close the connection
            for (var i = 0; i < 4; i++)
            {
                Assert.AreEqual(Ping, (await client.ReceiveFrameAsync(cts.Token)).Opcode);
            }

            Assert.IsFalse(handler.Ended.Task.IsCompleted);
        }

        Assert.AreEqual(FrameType.Close, await handler.Ended.Task.WaitAsync(cts.Token));

        await heartbeat.WaitUntilUnusedAsync(cts.Token);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestKeepAliveCanBeDisabled(ServerEngine engine)
    {
        using var heartbeat = new FastHeartbeat();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var websocket = Ws.Functional()
                          .DisableKeepAlive()
                          .OnMessage((connection, message) => connection.WriteAsync(message.Data));

        await using var host = await TestHost.RunAsync(websocket, engine: engine);

        await using var client = new RawWebSocketClient();

        await client.ConnectAsync("127.0.0.1", host.Port, cts.Token);

        await Task.Delay(SeveralBeats, cts.Token);

        await client.SendTextInTcpChunksAsync("first", 64, cts.Token);

        Assert.AreEqual("first", await client.ReceiveTextFrameAsync(cts.Token));
    }

    [IoxideTestMethod]
    public async Task TestIdleClientSurvivesTheReadTimeout()
    {
        using var heartbeat = new FastHeartbeat();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        var websocket = Ws.Functional().OnMessage((connection, message) => connection.WriteAsync(message.Data));

        var port = (ushort)TestHost.NextPort();

        var options = new EngineOptions { Tcp = new TcpTransportOptions { ReadTimeoutMs = 1000 } };

        var server = Host.Create(options: options).Handler(websocket).Bind(IPAddress.Loopback, port);

        await server.StartAsync();

        try
        {
            using var client = new ClientWebSocket();

            await client.ConnectAsync(new Uri($"ws://localhost:{port}"), cts.Token);

            var receiving = client.ReceiveAsync(new byte[16], cts.Token);

            await Task.Delay(TimeSpan.FromSeconds(3), cts.Token);

            await client.SendAsync("still here"u8.ToArray(), WebSocketMessageType.Text, true, cts.Token);

            Assert.AreEqual(10, (await receiving).Count);
        }
        finally
        {
            await server.StopAsync();
        }
    }

    #endregion

    #region Supporting data structures

    private sealed class PushOnlyHandler : IImperativeHandler
    {

        public TaskCompletionSource<FrameType> Ended { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask HandleAsync(IImperativeConnection connection)
        {
            try
            {
                await Task.Delay(Timeout.Infinite, connection.Aborted);
            }
            catch (OperationCanceledException)
            {
                Ended.SetResult((await connection.ReadFrameAsync()).Type);
            }
        }

    }

    #endregion

}
