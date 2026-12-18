using System.Net;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.StaticWebsites;
using GenHTTP.Testing.Acceptance.Utilities;

namespace GenHTTP.Testing.Acceptance.Modules.StaticWebsites;

[TestClass]
public sealed class StaticWebsiteTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestWithIndex(ServerEngine engine)
    {
        var tree = VirtualTree.Create()
                              .Add("index.html", Resource.FromString("Index 1"))
                              .Add("sub", VirtualTree.Create().Add("index.htm", Resource.FromString("Index 2")));

        await using var runner = await TestHost.RunAsync(StaticWebsite.From(tree), engine: engine);

        using var indexResponse = await runner.GetResponseAsync();
        Assert.AreEqual("Index 1", await indexResponse.GetContentAsync());

        using var subIndexResponse = await runner.GetResponseAsync("/sub/");
        Assert.AreEqual("Index 2", await subIndexResponse.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestNoIndex(ServerEngine engine)
    {
        var tree = VirtualTree.Create()
                              .Add("sub", VirtualTree.Create());

        await using var runner = await TestHost.RunAsync(StaticWebsite.From(tree), engine: engine);

        using var indexResponse = await runner.GetResponseAsync();
        await indexResponse.AssertStatusAsync(HttpStatusCode.NotFound);

        using var subIndexResponse = await runner.GetResponseAsync("/sub/");
        await subIndexResponse.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestUnknownIntermediateSegmentIsNotFound(ServerEngine engine)
    {
        var tree = VirtualTree.Create()
                              .Add("index.html", Resource.FromString("Index"));

        await using var runner = await TestHost.RunAsync(StaticWebsite.From(tree), engine: engine);

        using var response = await runner.GetResponseAsync("/unknown/sub/");

        await response.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public void TestConcernChaining()
    {
        var site = StaticWebsite.From(VirtualTree.Create());

        Chain.Works(site);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestDirectoryWithIndex(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(StaticWebsite.From(CreateWebsite()), engine: engine);

        using var indexResponse = await runner.GetResponseAsync();

        await indexResponse.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Index 1", await indexResponse.GetContentAsync());

        using var subIndexResponse = await runner.GetResponseAsync("/sub/");

        await subIndexResponse.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Index 2", await subIndexResponse.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestDirectoryFile(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(StaticWebsite.From(CreateWebsite()), engine: engine);

        using var response = await runner.GetResponseAsync("/sub/file.txt");

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("text/plain", response.GetContentHeader("Content-Type"));
        Assert.AreEqual("This is a file", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestDirectoryUnknownRouteIsNotFound(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(StaticWebsite.From(CreateWebsite()), engine: engine);

        using var file = await runner.GetResponseAsync("/unknown.html");
        await file.AssertStatusAsync(HttpStatusCode.NotFound);

        using var directory = await runner.GetResponseAsync("/unknown/");
        await directory.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public void TestDirectoryConcernChaining()
    {
        var site = StaticWebsite.From(Directory.CreateTempSubdirectory());

        Chain.Works(site);
    }

    private static string CreateWebsite()
    {
        var root = Directory.CreateTempSubdirectory();

        File.WriteAllText(Path.Combine(root.FullName, "index.html"), "Index 1");

        var sub = root.CreateSubdirectory("sub");

        File.WriteAllText(Path.Combine(sub.FullName, "index.htm"), "Index 2");
        File.WriteAllText(Path.Combine(sub.FullName, "file.txt"), "This is a file");

        return root.FullName;
    }

}
