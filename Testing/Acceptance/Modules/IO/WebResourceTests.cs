using System.Net;

using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Files;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Testing.Acceptance.Utilities;

namespace GenHTTP.Testing.Acceptance.Modules.IO;

[TestClass]
public class WebResourceTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestLifecycle(ServerEngine engine)
    {
        var port = TestHost.NextPort();

        var resource = Resource.FromWeb($"http://localhost:{port}/source");

        var source = Content.From(Resource.FromString("Hello World"));

        var target = Content.From(resource);

        using var response = await RunAsync(source, target, engine, port);

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("Hello World", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestOverwrites(ServerEngine engine)
    {
        var port = TestHost.NextPort();

        var resource = Resource.FromWeb(new Uri($"http://localhost:{port}/source"))
                               .Modified(new DateTime(2005, 12, 3, 12, 0, 0, DateTimeKind.Utc))
                               .Type(ContentType.ApplicationJson)
                               .Name("Test.txt");

        var source = Content.From(Resource.FromString("Hello World"));

        var target = Asset.From(resource)
                          .AsDownload();

        using var response = await RunAsync(source, target, engine, port);

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("application/json", response.GetContentHeader("Content-Type"));
        Assert.AreEqual("attachment; filename=\"Test.txt\"", response.GetContentHeader("Content-Disposition"));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestChangesOfSourceAreDetected(ServerEngine engine)
    {
        var modified = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        var source = new FunctionalHandler(r => r.Respond()
                                                 .Content("Hello World")
                                                 .Header("Last-Modified", modified.ToString("r"))
                                                 .Build());

        await using var upstream = await TestHost.RunAsync(source, defaults: false, engine: engine);

        await using var runner = await TestHost.RunAsync(Content.From(Resource.FromWeb(upstream.GetUrl("/file.txt"))), engine: engine);

        var first = await GetETagAsync(runner);

        Assert.AreEqual(first, await GetETagAsync(runner));

        modified = modified.AddDays(1);

        Assert.AreNotEqual(first, await GetETagAsync(runner));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestUnavailableSourceIsNotServed(ServerEngine engine)
    {
        await using var upstream = await TestHost.RunAsync(Layout.Create(), engine: engine);

        var resource = Resource.FromWeb(upstream.GetUrl("/missing.txt")).Build();

        var handler = new AsyncFunctionalHandler(async r =>
        {
            await using var content = await resource.GetContentAsync();
            return r.Respond().Content("Should not be reached").Build();
        });

        await using var runner = await TestHost.RunAsync(handler, engine: engine);

        using var response = await runner.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.InternalServerError);
    }

    private static async Task<string> GetETagAsync(TestHost runner)
    {
        using var response = await runner.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("Hello World", await response.GetContentAsync());

        return response.GetHeader("ETag")!;
    }

    [TestMethod]
    public void TestBuilderDoesRequireHttp()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => Resource.FromWeb("file:///test.txt").Build());
    }

    [TestMethod]
    public void TestBuilderDoesRequireAbsolute()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Resource.FromWeb("./test.txt").Build());
    }

    [TestMethod]
    public void TestBuilderDoesRequireUri()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Resource.FromWeb("http://").Build());
    }

    private async Task<HttpResponseMessage> RunAsync(IHandlerBuilder source, IHandlerBuilder target, ServerEngine engine, int port)
    {
        var app = Layout.Create()
                        .Add("source", source)
                        .Add("target", target);

        var runner = new TestHost(app.Build(), serverEngine: engine);

        runner.Host.Port((ushort)port).Handler(app);

        await runner.StartAsync();

        using var client = new HttpClient();

        return await client.GetAsync($"http://localhost:{port}/target");
    }

}
