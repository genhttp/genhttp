using System.Buffers;
using System.Net;
using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using StringContent = GenHTTP.Modules.IO.Strings.StringContent;

namespace GenHTTP.Testing.Acceptance.Engine;

[TestClass]
public sealed class ResponseTests
{

    /// <summary>
    /// As a developer, I'd like to use all of the response builders methods.
    /// </summary>
    [TestMethod]
    [MultiEngineTest]
    public async Task TestProperties(ServerEngine engine)
    {
        var provider = new ResponseProvider();

        var router = Layout.Create().Index(provider.Wrap());

        await using var runner = await TestHost.RunAsync(router, engine: engine);

        using var response = await runner.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("Hello World", await response.GetContentAsync());
        Assert.AreEqual("text/x-custom", response.GetContentHeader("Content-Type"));

        Assert.AreEqual("Test Runner", response.GetHeader("X-Powered-By"));
    }

    /// <summary>
    /// As a client, I'd like a response containing an empty body to return a Content-Length of 0.
    /// </summary>
    [TestMethod]
    [MultiEngineTest]
    public async Task TestEmptyBody(ServerEngine engine)
    {
        var provider = new ResponseProvider();

        var router = Layout.Create().Index(provider.Wrap());

        await using var runner = await TestHost.RunAsync(router, engine: engine);

        var request = runner.GetRequest();
        request.Method = HttpMethod.Post;

        using var response = await runner.GetResponseAsync(request);

        AssertX.IsNullOrEmpty(response.GetContentHeader("Content-Type"));

        Assert.AreEqual("0", response.GetContentHeader("Content-Length"));
    }

    /// <summary>
    /// As a developer, I want content that writes until nobody listens
    /// to learn from flushing that the client has left.
    /// </summary>
    [TestMethod]
    [MultiEngineTest]
    public async Task TestFlushFailsOnceClientLeft(ServerEngine engine)
    {
        var failed = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);

        var handler = Handler.From(r => r.Respond().Content(new EndlessContent(failed)).Build());

        await using var runner = await TestHost.RunAsync(handler, defaults: false, engine: engine);

        using (var client = TestHost.GetClient())
        using (var response = await client.SendAsync(runner.GetRequest(), HttpCompletionOption.ResponseHeadersRead))
        {
            await using var body = await response.Content.ReadAsStreamAsync();

            Assert.IsGreaterThan(0, await body.ReadAsync(new byte[1024]));
        }

        Assert.IsInstanceOfType<IOException>(await failed.Task.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    private sealed class EndlessContent(TaskCompletionSource<Exception> failed) : IResponseContent
    {
        private static readonly byte[] Chunk = new byte[4096];

        public ulong? Length => null;

        public ContentType? Type => ContentType.ApplicationOctetStream;

        public ReadOnlyMemory<byte>? Encoding => null;

        public ValueTask<ulong?> CalculateChecksumAsync() => new((ulong?)null);

        public async ValueTask WriteAsync(IResponseSink sink)
        {
            try
            {
                while (true)
                {
                    sink.Writer.Write(Chunk);

                    await sink.FlushAsync();
                }
            }
            catch (Exception e)
            {
                failed.TrySetResult(e);
                throw;
            }
        }

    }

    private class ResponseProvider : IHandler
    {

        public ResponseProvider()
        {
            Modified = DateTime.Now.AddDays(-10);
        }

        public DateTime Modified { get; }

        public ValueTask PrepareAsync(IServer server) => ValueTask.CompletedTask;

        public ValueTask<IResponse?> HandleAsync(IRequest request)
        {
            if (request.Header.Method == RequestMethod.Post)
            {
                return new(request.Respond()
                                  .Content(new StringContent("", new("")))
                                  .Build());
            }

            return new(request.Respond()
                              .Content(new StringContent("Hello World", new("text/x-custom")))
                              .Header("X-Powered-By", "Test Runner")
                              .Build());
        }

    }

}
