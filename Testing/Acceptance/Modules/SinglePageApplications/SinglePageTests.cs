using System.Net;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.SinglePageApplications;
using GenHTTP.Testing.Acceptance.Engine;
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
    public void TestDirectoryNegativeRefreshIntervalIsRejected()
    {
        // not -1 milliseconds, as this is Timeout.InfiniteTimeSpan
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => SinglePageApplication.From(CreateRoot()).RefreshInterval(TimeSpan.FromSeconds(-1)));
    }

    [TestMethod]
    public async Task TestDirectoryPinnedSnapshotIgnoresFilesAddedLater()
    {
        if (!Engines.IoxideEnabled()) return;

        var root = CreateRoot();

        await File.WriteAllTextAsync(Path.Combine(root, "some.txt"), "This is some text file :)");

        var spa = SinglePageApplication.From(root)
                                       .RefreshInterval(Timeout.InfiniteTimeSpan);

        await using var runner = await TestHost.RunAsync(spa, engine: ServerEngine.Ioxide);

        await File.WriteAllTextAsync(Path.Combine(root, "added.txt"), "Added after the snapshot");

        // only the snapshot taken by ioxide.file misses a file that exists on disk
        using var added = await runner.GetResponseAsync("/added.txt");
        await added.AssertStatusAsync(HttpStatusCode.NotFound);

        using var existing = await runner.GetResponseAsync("/some.txt");
        await existing.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("This is some text file :)", await existing.GetContentAsync());
    }

    [TestMethod]
    public async Task TestDirectoryZeroIntervalPicksUpFilesAddedLater()
    {
        if (!Engines.IoxideEnabled()) return;

        var root = CreateRoot();

        await File.WriteAllTextAsync(Path.Combine(root, "some.txt"), "This is some text file :)");

        var spa = SinglePageApplication.From(root)
                                       .RefreshInterval(TimeSpan.Zero);

        await using var runner = await TestHost.RunAsync(spa, engine: ServerEngine.Ioxide);

        using var existing = await runner.GetResponseAsync("/some.txt");
        await existing.AssertStatusAsync(HttpStatusCode.OK);

        await File.WriteAllTextAsync(Path.Combine(root, "added.txt"), "Added after the snapshot");

        using var added = await runner.GetResponseAsync("/added.txt");
        await added.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Added after the snapshot", await added.GetContentAsync());
    }

    private static string CreateRoot()
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        Directory.CreateDirectory(tempDirectory);

        return tempDirectory;
    }
}
