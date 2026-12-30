using System.Threading.Channels;

using GenHTTP.Adapters.AspNetCore;

using GenHTTP.Api.Infrastructure;

using GenHTTP.Modules.ServerSentEvents;

using GenHTTP.Testing.Acceptance.Utilities;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace GenHTTP.Testing.Acceptance.Modules.ServerSentEvents;

[TestClass]
public sealed class KeepAliveTests
{

    #region Tests

    [TestMethod]
    [MultiEngineTest]
    public async Task TestIdleConnectionIsKeptAliveUntilClientIsGone(ServerEngine engine)
    {
        var generator = new WaitingGenerator();

        await using var host = await TestHost.RunAsync(EventSource.Create().Generator(generator.RunAsync), engine: engine);

        await TestKeepAliveAsync(generator, host.Port, "/");
    }

    [TestMethod]
    public async Task TestIdleConnectionIsKeptAliveByAdapter()
    {
        var generator = new WaitingGenerator();

        var port = TestHost.NextPort();

        var builder = WebApplication.CreateBuilder();

        builder.WebHost.UseUrls($"http://localhost:{port}");

        await using var app = builder.Build();

        app.Map("/events", EventSource.Create().Generator(generator.RunAsync));

        await app.StartAsync();

        await TestKeepAliveAsync(generator, port, "/events");
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestKeepAliveCanBeDisabled(ServerEngine engine)
    {
        using var heartbeat = new FastHeartbeat();

        var source = EventSource.Create()
                                .DisableKeepAlive()
                                .Generator(async connection =>
                                {
                                    await Task.Delay(TimeSpan.FromSeconds(1));
                                    await connection.DataAsync("done");
                                });

        await using var host = await TestHost.RunAsync(source, engine: engine);

        using var response = await host.GetResponseAsync();

        Assert.AreEqual("data: done\n\n", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestConcurrentEventsAreNotInterleaved(ServerEngine engine)
    {
        const int sources = 4, events = 100;

        var source = EventSource.Create()
                                .Generator(async connection =>
                                {
                                    await Task.WhenAll(Enumerable.Range(0, sources).Select(s => Task.Run(async () =>
                                    {
                                        for (var i = 0; i < events; i++)
                                        {
                                            await connection.DataAsync($"{s}", eventType: $"{s}", eventId: $"{s}");
                                        }
                                    })));
                                });

        await using var host = await TestHost.RunAsync(source, engine: engine);

        using var response = await host.GetResponseAsync();

        var received = (await response.GetContentAsync()).Split("\n\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.HasCount(sources * events, received);

        foreach (var entry in received)
        {
            var id = entry[^1];

            Assert.AreEqual($"event: {id}\nid: {id}\ndata: {id}", entry);
        }
    }

    #endregion

    #region Helpers

    private static async Task TestKeepAliveAsync(WaitingGenerator generator, int port, string path)
    {
        using var heartbeat = new FastHeartbeat();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        using (var client = new HttpClient())
        {
            await using var stream = await client.GetStreamAsync($"http://localhost:{port}{path}", cts.Token);

            using var reader = new StreamReader(stream);

            for (var i = 0; i < 2; i++)
            {
                Assert.AreEqual(":", await reader.ReadLineAsync(cts.Token));
                Assert.AreEqual("", await reader.ReadLineAsync(cts.Token));
            }

            await generator.Events.Writer.WriteAsync("event", cts.Token);

            Assert.AreEqual("data: event", await reader.ReadLineAsync(cts.Token));
        }

        await generator.Woken.Task.WaitAsync(cts.Token);

        await heartbeat.WaitUntilUnusedAsync(cts.Token);
    }

    private sealed class WaitingGenerator
    {

        public Channel<string> Events { get; } = Channel.CreateUnbounded<string>();

        public TaskCompletionSource Woken { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask RunAsync(IEventConnection connection)
        {
            try
            {
                await foreach (var entry in Events.Reader.ReadAllAsync(connection.Aborted))
                {
                    await connection.DataAsync(entry);
                }
            }
            catch (OperationCanceledException) when (!connection.Connected)
            {
                Woken.SetResult();
                throw;
            }
        }

    }

    #endregion

}
