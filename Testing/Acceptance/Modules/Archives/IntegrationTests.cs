using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Text;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Archives;
using GenHTTP.Modules.DirectoryBrowsing;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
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

    /// <summary>
    /// As a developer, I can serve and browse an archive created via "tar -cf site.tar .",
    /// where all paths are relative to the current folder.
    /// </summary>
    [TestMethod]
    [MultiEngineTest]
    public async Task TestTarOfCurrentFolder(ServerEngine engine)
    {
        using var archive = new MemoryStream();

        await using (var writer = new TarWriter(archive, leaveOpen: true))
        {
            await writer.WriteEntryAsync(new PaxTarEntry(TarEntryType.Directory, "./"));
            await writer.WriteEntryAsync(new PaxTarEntry(TarEntryType.Directory, "./docs/"));
            await writer.WriteEntryAsync(GetFile("./index.txt", "Index"));
            await writer.WriteEntryAsync(GetFile("./docs/readme.txt", "Read me"));
        }

        var file = Path.Combine(Directory.CreateTempSubdirectory().FullName, "site.tar");

        await File.WriteAllBytesAsync(file, archive.ToArray());

        var tree = ArchiveTree.From(Resource.FromFile(file)).Build();

        var app = Layout.Create()
                        .Add("files", StaticWebsite.From(tree))
                        .Add("browse", Listing.From(tree));

        await using var runner = await TestHost.RunAsync(app, engine: engine);

        using var root = await runner.GetResponseAsync("/files/index.txt");
        Assert.AreEqual("Index", await root.GetContentAsync());

        using var nested = await runner.GetResponseAsync("/files/docs/readme.txt");
        Assert.AreEqual("Read me", await nested.GetContentAsync());

        using var missingFile = await runner.GetResponseAsync("/files/docs/other.txt");
        await missingFile.AssertStatusAsync(HttpStatusCode.NotFound);

        using var missingFolder = await runner.GetResponseAsync("/files/other/readme.txt");
        await missingFolder.AssertStatusAsync(HttpStatusCode.NotFound);

        using var listing = await runner.GetResponseAsync("/browse/");
        AssertX.Contains("docs", await listing.GetContentAsync());
    }

    private static PaxTarEntry GetFile(string name, string content) => new(TarEntryType.RegularFile, name)
    {
        DataStream = new MemoryStream(Encoding.UTF8.GetBytes(content))
    };

}
