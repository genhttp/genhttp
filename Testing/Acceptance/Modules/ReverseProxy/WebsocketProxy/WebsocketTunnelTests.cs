using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Text;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.ReverseProxy;

namespace GenHTTP.Testing.Acceptance.Modules.ReverseProxy.WebsocketProxy;

[TestClass]
public class WebsocketTunnelTests
{
    [TestMethod]
    [MultiEngineTest]
    public async Task TestSecureUpstream(ServerEngine engine)
    {
        await using var upstreamServer = new TestHost(Layout.Create().Build(), false);

        var securePort = TestHost.NextPort();
        var cert = CertificateProvider.From(await Utilities.Security.GetCertificateAsync());

        upstreamServer.Host.Handler(GenHTTP.Modules.Websockets.Websocket.Functional()
                                           .OnConnected(_ => ValueTask.CompletedTask)
                                           .OnMessage(async (connection, message) => await connection.WriteAsync(message.Data))
                                           .OnClose((_, __) => ValueTask.CompletedTask))
                       .Bind(IPAddress.Any, (ushort)securePort, cert, SslProtocols.Tls12);

        await upstreamServer.StartAsync();

        var proxy = Proxy.Create().Upstream($"https://localhost:{securePort}");

        await using var runner = await TestHost.RunAsync(proxy, engine: engine);

        // The proxy connects to the upstream over TLS using default (non-bypassed) certificate
        // validation, so a self-signed test certificate is correctly rejected as untrusted - this
        // exercises the SslStream upgrade path in RawWebsocketConnection, not a successful tunnel.
        using var client = new ClientWebSocket();

        client.Options.CollectHttpResponseDetails = true;

        var exception = await Assert.ThrowsExactlyAsync<WebSocketException>(() =>
            client.ConnectAsync(new Uri($"ws://localhost:{runner.Port}"), CancellationToken.None));

        Assert.AreEqual(WebSocketError.NotAWebSocket, exception.WebSocketErrorCode);
        Assert.AreEqual(HttpStatusCode.BadGateway, client.HttpStatusCode);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestBasics(ServerEngine engine)
    {
        (TestSetup setup, int port) = await TestSetup.CreateAsync(engine);

        var client = new ClientWebSocket();
        
        await client.ConnectAsync(new Uri($"ws://localhost:{port}"), CancellationToken.None);
        
        var message = "Hello from the other side?"u8.ToArray();
        
        await client.SendAsync(
            message, 
            WebSocketMessageType.Text, 
            true, 
            CancellationToken.None);
        
        var responseBuffer = new byte[message.Length];
        await client.ReceiveAsync(new ArraySegment<byte>(responseBuffer), CancellationToken.None);

        Assert.AreEqual("Hello from the other side?", Encoding.UTF8.GetString(responseBuffer));

        await setup.DisposeAsync();
    }
    
    [TestMethod]
    [MultiEngineTest]
    public async Task TestTunnelIsClosedWithTheClient(ServerEngine engine)
    {
        var closed = new TaskCompletionSource();

        var websocket = GenHTTP.Modules.Websockets.Websocket.Functional()
                               .OnClose(async (connection, _) =>
                               {
                                   await connection.CloseAsync();
                                   closed.TrySetResult();
                               });

        await using var upstream = await TestHost.RunAsync(websocket, defaults: false, engine: engine);

        await using var runner = await TestHost.RunAsync(Proxy.Create().Upstream(upstream.GetUrl()), engine: engine);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        using var client = new ClientWebSocket();

        await client.ConnectAsync(new Uri($"ws://localhost:{runner.Port}"), timeout.Token);

        await client.CloseAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token);

        Assert.AreEqual(WebSocketState.Closed, client.State);
        Assert.AreEqual(WebSocketCloseStatus.NormalClosure, client.CloseStatus);

        await closed.Task.WaitAsync(timeout.Token);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestUnreachableUpstream(ServerEngine engine)
    {
        // nobody is listening here
        await AssertBadGatewayAsync(engine, $"http://localhost:{TestHost.NextPort()}");
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestUpstreamRefusingToUpgrade(ServerEngine engine)
    {
        await using var upstream = await TestHost.RunAsync(Layout.Create(), engine: engine);

        await AssertBadGatewayAsync(engine, upstream.GetUrl());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestInvalidUpgradeDoesNotKeepUpstreamConnected(ServerEngine engine)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        var upstream = Task.Run(async () =>
        {
            using var socket = await listener.AcceptSocketAsync(timeout.Token);

            var buffer = new byte[4096];

            await socket.ReceiveAsync(buffer, timeout.Token);
            await socket.SendAsync("HTTP/1.1 101 Switching Protocols\r\n\r\n"u8.ToArray(), timeout.Token);

            return await socket.ReceiveAsync(buffer, timeout.Token);
        });

        var proxy = Proxy.Create().Upstream($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}");

        await using var runner = await TestHost.RunAsync(proxy, engine: engine);

        var request = runner.GetRequest(method: HttpMethod.Post);

        request.Headers.Add("Connection", "Upgrade");
        request.Headers.Add("Upgrade", "websocket");
        request.Headers.Add("Sec-WebSocket-Version", "13");
        request.Headers.Add("Sec-WebSocket-Key", "dGhlIHNhbXBsZSBub25jZQ==");

        using var response = await runner.GetResponseAsync(request);

        await response.AssertStatusAsync(HttpStatusCode.MethodNotAllowed);

        Assert.AreEqual(0, await upstream);
    }

    private static async Task AssertBadGatewayAsync(ServerEngine engine, string upstream)
    {
        await using var runner = await TestHost.RunAsync(Proxy.Create().Upstream(upstream), engine: engine);

        using var client = new ClientWebSocket();

        client.Options.CollectHttpResponseDetails = true;

        await Assert.ThrowsExactlyAsync<WebSocketException>(() => client.ConnectAsync(new Uri($"ws://localhost:{runner.Port}"), CancellationToken.None));

        Assert.AreEqual(HttpStatusCode.BadGateway, client.HttpStatusCode);
    }

    private class TestSetup : IAsyncDisposable
    {
        private readonly TestHost _target;

        private TestSetup(TestHost source, TestHost target)
        {
            Runner = source;
            _target = target;
        }

        public TestHost Runner { get; }

        public static async Task<(TestSetup, int)> CreateAsync(ServerEngine engine)
        {
            var upstreamServer = new TestHost(Layout.Create().Build(), false, serverEngine: engine);

            await upstreamServer.Host.Handler(GenHTTP.Modules.Websockets.Websocket.Functional()
                    .OnConnected(_ =>
                    {
                        return ValueTask.CompletedTask;
                    })
                    .OnMessage(async (connection, message) =>
                    {
                        await connection.WriteAsync(message.Data);
                    })
                    .OnClose((_, __) =>
                    {
                        return ValueTask.CompletedTask;
                    }))
                    .StartAsync();

            // proxying server
            var proxy = Proxy.Create()
                .Upstream("http://localhost:" + upstreamServer.Port);

            var runner = new TestHost(Layout.Create().Build(), serverEngine: engine);

            await runner.Host.Handler(proxy)
                .StartAsync();

            return (new TestSetup(runner, upstreamServer), runner.Port);
        }

        #region IDisposable Support

        private bool _disposedValue;

        protected virtual async ValueTask DisposeAsync(bool disposing)
        {
            if (!_disposedValue)
            {
                if (disposing)
                {
                    await Runner.DisposeAsync();
                    await _target.DisposeAsync();
                }

                _disposedValue = true;
            }
        }

        public ValueTask DisposeAsync() => DisposeAsync(true);

        #endregion

    }
}