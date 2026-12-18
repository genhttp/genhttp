using System.IO.Compression;
using System.Net;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Archives;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.StaticWebsites;

namespace GenHTTP.Testing.Acceptance.Modules.Archives;

[TestClass]
public class IntegrationTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestStaticFiles(ServerEngine engine)
    {
        var tree = ArchiveTree.From(Resource.FromAssembly("Archive.zip"));

        var app = StaticWebsite.From(tree);

        await using var runner = await TestHost.RunAsync(app, engine: engine);

        using var response = await runner.GetResponseAsync("/SubDir/SubFile.txt");

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("2", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestLargeEntry(ServerEngine engine)
    {
        var content = new byte[1024 * 1024];
        new Random(42).NextBytes(content);

        var archive = Path.Combine(Directory.CreateTempSubdirectory().FullName, "Archive.zip");

        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        using (var entry = zip.CreateEntry("large.bin").Open())
        {
            entry.Write(content);
        }

        var app = StaticWebsite.From(ArchiveTree.From(Resource.FromFile(archive)));

        await using var runner = await TestHost.RunAsync(app, engine: engine);

        using var response = await runner.GetResponseAsync("/large.bin");

        await response.AssertStatusAsync(HttpStatusCode.OK);
        CollectionAssert.AreEqual(content, await response.Content.ReadAsByteArrayAsync());
    }

}
