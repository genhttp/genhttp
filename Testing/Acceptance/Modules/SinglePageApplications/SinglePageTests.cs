using System.Net;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Compression.Algorithms;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.SinglePageApplications;
using GenHTTP.Modules.SinglePageApplications.Provider;
using GenHTTP.Testing.Acceptance.Utilities;

namespace GenHTTP.Testing.Acceptance.Modules.SinglePageApplications;

[TestClass]
public sealed class SinglePageTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestIndex(ServerEngine engine)
    {
        var root = CreateRoot();

        await FileUtil.WriteTextAsync(Path.Combine(root, "index.html"), "This is the index!");

        await using var runner = await TestHost.RunAsync(SinglePageApplication.From(ResourceTree.FromDirectory(root)), engine: engine);

        using var index = await runner.GetResponseAsync("/");

        await index.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("text/html", index.GetContentHeader("Content-Type"));

        var content = await index.GetContentAsync();

        Assert.AreEqual("This is the index!", content);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestIndexServedWithRouting(ServerEngine engine)
    {
        var root = CreateRoot();

        await FileUtil.WriteTextAsync(Path.Combine(root, "index.html"), "This is the index!");

        var spa = SinglePageApplication.From(ResourceTree.FromDirectory(root))
                                       .ServerSideRouting();

        await using var runner = await TestHost.RunAsync(spa, engine: engine);

        using var index = await runner.GetResponseAsync("/some-route/");

        await index.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("text/html", index.GetContentHeader("Content-Type"));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestMissingFilesAreNotRouted(ServerEngine engine)
    {
        var root = CreateRoot();

        await FileUtil.WriteTextAsync(Path.Combine(root, "index.html"), "This is the index!");

        var spa = SinglePageApplication.From(ResourceTree.FromDirectory(root))
                                       .ServerSideRouting();

        await using var runner = await TestHost.RunAsync(spa, engine: engine);

        using var robots = await runner.GetResponseAsync("/robots.txt");

        await robots.AssertStatusAsync(HttpStatusCode.NotFound);

        using var script = await runner.GetResponseAsync("/assets/app.js");

        await script.AssertStatusAsync(HttpStatusCode.NotFound);

        using var route = await runner.GetResponseAsync("/packages/GenHTTP.Core/versions");

        await route.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("This is the index!", await route.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestMissingWellKnownResourcesAreNotRouted(ServerEngine engine)
    {
        var root = CreateRoot();

        await FileUtil.WriteTextAsync(Path.Combine(root, "index.html"), "This is the index!");

        Directory.CreateDirectory(Path.Combine(root, ".well-known"));

        await FileUtil.WriteTextAsync(Path.Combine(root, ".well-known", "security.txt"), "Contact: mailto:security@example.com");

        var spa = SinglePageApplication.From(ResourceTree.FromDirectory(root))
                                       .ServerSideRouting();

        await using var runner = await TestHost.RunAsync(spa, engine: engine);

        using var existing = await runner.GetResponseAsync("/.well-known/security.txt");

        await existing.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Contact: mailto:security@example.com", await existing.GetContentAsync());

        using var missing = await runner.GetResponseAsync("/.well-known/openid-configuration");

        await missing.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestRoutesWithDots(ServerEngine engine)
    {
        var root = CreateRoot();

        await FileUtil.WriteTextAsync(Path.Combine(root, "index.html"), "This is the index!");

        var spa = SinglePageApplication.From(ResourceTree.FromDirectory(root))
                                       .ServerSideRouting(ignoreFiles: false);

        await using var runner = await TestHost.RunAsync(spa, engine: engine);

        using var route = await runner.GetResponseAsync("/users/john.doe");

        await route.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("This is the index!", await route.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestNoIndex(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(SinglePageApplication.From(ResourceTree.FromDirectory(CreateRoot())), engine: engine);

        using var index = await runner.GetResponseAsync("/");

        await index.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestFile(ServerEngine engine)
    {
        var root = CreateRoot();

        await FileUtil.WriteTextAsync(Path.Combine(root, "some.txt"), "This is some text file :)");

        await using var runner = await TestHost.RunAsync(SinglePageApplication.From(ResourceTree.FromDirectory(root)), engine: engine);

        using var index = await runner.GetResponseAsync("/some.txt");

        await index.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("text/plain", index.GetContentHeader("Content-Type"));

        var content = await index.GetContentAsync();

        Assert.AreEqual("This is some text file :)", content);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestNoFile(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(SinglePageApplication.From(ResourceTree.FromDirectory(CreateRoot())), engine: engine);

        using var index = await runner.GetResponseAsync("/nope.txt");

        await index.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public void TestConcernChaining()
    {
        var app = SinglePageApplication.From(ResourceTree.FromDirectory(CreateRoot()));

        Chain.Works(app);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestDirectoryServesIndexAndFiles(ServerEngine engine)
    {
        var root = CreateRoot();

        await File.WriteAllTextAsync(Path.Combine(root, "index.html"), "This is the index!");
        await File.WriteAllTextAsync(Path.Combine(root, "some.txt"), "This is some text file :)");

        await using var runner = await TestHost.RunAsync(SinglePageApplication.From(root), engine: engine);

        using var index = await runner.GetResponseAsync("/");

        await index.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("text/html", index.GetContentHeader("Content-Type"));
        Assert.AreEqual("This is the index!", await index.GetContentAsync());

        using var file = await runner.GetResponseAsync("/some.txt");

        await file.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("text/plain", file.GetContentHeader("Content-Type"));
        Assert.AreEqual("This is some text file :)", await file.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestDirectoryServesIndexWithRouting(ServerEngine engine)
    {
        var root = CreateRoot();

        await File.WriteAllTextAsync(Path.Combine(root, "index.html"), "This is the index!");

        var spa = SinglePageApplication.From(root)
                                       .ServerSideRouting();

        await using var runner = await TestHost.RunAsync(spa, engine: engine);

        using var route = await runner.GetResponseAsync("/users/42");

        await route.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("This is the index!", await route.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestOnlyGetAndHeadAreRouted(ServerEngine engine)
    {
        var root = CreateRoot();

        await FileUtil.WriteTextAsync(Path.Combine(root, "index.html"), "This is the index!");

        var spa = SinglePageApplication.From(ResourceTree.FromDirectory(root))
                                       .ServerSideRouting();

        await using var runner = await TestHost.RunAsync(spa, engine: engine);

        using var headRequest = runner.GetRequest("/users/42", HttpMethod.Head);

        using var head = await runner.GetResponseAsync(headRequest);

        await head.AssertStatusAsync(HttpStatusCode.OK);

        using var postRequest = runner.GetRequest("/users/42", HttpMethod.Post);

        using var post = await runner.GetResponseAsync(postRequest);

        await post.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestDirectoryNoFile(ServerEngine engine)
    {
        var root = CreateRoot();

        await File.WriteAllTextAsync(Path.Combine(root, "index.html"), "This is the index!");

        await using var runner = await TestHost.RunAsync(SinglePageApplication.From(root), engine: engine);

        using var response = await runner.GetResponseAsync("/nope.txt");

        await response.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public void TestDirectoryConcernChaining()
    {
        var app = SinglePageApplication.From(new DirectoryInfo(CreateRoot()));

        Chain.Works(app);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestWebAssemblyIsCompressed(ServerEngine engine)
    {
        var root = CreateRoot();

        await File.WriteAllBytesAsync(Path.Combine(root, "app.wasm"), new byte[64 * 1024]);

        await using var runner = await TestHost.RunAsync(SinglePageApplication.From(root), engine: engine);

        var request = runner.GetRequest("/app.wasm");
        request.Headers.Add("Accept-Encoding", "br");

        using var response = await runner.GetResponseAsync(request);

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("application/wasm", response.GetContentHeader("Content-Type"));
        Assert.AreEqual("br", response.GetContentHeader("Content-Encoding"));
    }

    [TestMethod]
    [MultiEngineTest]
    public Task TestPrecompressedFilesFromDirectory(ServerEngine engine)
        => TestPrecompressedAsync(engine, SinglePageApplication.From);

    [TestMethod]
    [MultiEngineTest]
    public Task TestPrecompressedFilesFromTree(ServerEngine engine)
        => TestPrecompressedAsync(engine, root => SinglePageApplication.From(ResourceTree.FromDirectory(root)));

    private static async Task TestPrecompressedAsync(ServerEngine engine, Func<string, SinglePageBuilder> factory)
    {
        var root = CreateRoot();

        await File.WriteAllTextAsync(Path.Combine(root, "app.wasm"), "original");
        await File.WriteAllTextAsync(Path.Combine(root, "app.wasm.br"), "precompressed");

        var spa = factory(root).AllowPrecompressed(new BrotliAlgorithm());

        await using var runner = await TestHost.RunAsync(spa, engine: engine);

        var request = runner.GetRequest("/app.wasm");
        request.Headers.Add("Accept-Encoding", "br");

        using var compressed = await runner.GetResponseAsync(request);

        await compressed.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("application/wasm", compressed.GetContentHeader("Content-Type"));
        Assert.AreEqual("br", compressed.GetContentHeader("Content-Encoding"));
        Assert.AreEqual("precompressed", await compressed.GetContentAsync());

        using var regular = await runner.GetResponseAsync("/app.wasm");

        await regular.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("original", await regular.GetContentAsync());
    }

    private static string CreateRoot()
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        Directory.CreateDirectory(tempDirectory);

        return tempDirectory;
    }
}
