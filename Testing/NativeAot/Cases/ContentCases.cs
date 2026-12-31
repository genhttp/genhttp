using System.Net;

using Cottle;

using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Archives;
using GenHTTP.Modules.DirectoryBrowsing;
using GenHTTP.Modules.ErrorHandling;
using GenHTTP.Modules.Files;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.Pages;
using GenHTTP.Modules.SinglePageApplications;
using GenHTTP.Modules.StaticWebsites;

namespace GenHTTP.Testing.NativeAot.Cases;

internal static class ContentCases
{

    internal static void Register(Suite suite)
    {
        suite.Add("Embedded resources", async engine =>
        {
            var app = Layout.Create()
                            .Add("resource", Content.From(Resource.FromAssembly(typeof(Suite).Assembly, "Website.index.html")))
                            .Add("tree", Assets.From(ResourceTree.FromAssembly(typeof(Suite).Assembly, "Resources")))
                            .Add("all", Assets.From(ResourceTree.FromAssembly(typeof(Suite).Assembly)))
                            .Add("website", StaticWebsite.From(ResourceTree.FromAssembly(typeof(Suite).Assembly, "Website")))
                            .Add("spa", SinglePageApplication.From(ResourceTree.FromAssembly(typeof(Suite).Assembly, "Website")).ServerSideRouting());

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/resource", "Home");
            await host.GetAsync("/tree/Website/index.html", "Home");
            await host.GetAsync("/all/Resources/Website/index.html", "Home");
            await host.GetAsync("/website/", "Home");
            await host.GetAsync("/website/about/", "About");
            await host.GetAsync("/spa/some/route", "Home");
        });

        suite.Add("File system", async engine =>
        {
            var directory = Directory.CreateTempSubdirectory("genhttp-aot");

            try
            {
                var text = new string('A', 8192);

                await File.WriteAllTextAsync(Path.Combine(directory.FullName, "file.txt"), text);

                var app = Layout.Create()
                                .Add("listing", Listing.From(ResourceTree.FromDirectory(directory)))
                                .Add("assets", Assets.From(directory.FullName))
                                .Add("file", Asset.From(Path.Combine(directory.FullName, "file.txt")));

                await using var host = await TestHost.RunAsync(app, engine: engine);

                await host.GetAsync("/listing/", "file.txt");
                await host.GetAsync("/listing/file.txt", text);
                await host.GetAsync("/assets/file.txt", text);
                await host.GetAsync("/file/", text);

#if NET11_0_OR_GREATER
                string[] algorithms = ["gzip", "br", "zstd"];
#else
                string[] algorithms = ["gzip", "br"];
#endif

                foreach (var algorithm in algorithms)
                {
                    await host.CompressedAsync("/assets/file.txt", algorithm);
                }
            }
            finally
            {
                directory.Delete(true);
            }
        });

        suite.Add("Archives", async engine =>
        {
            var app = Layout.Create()
                            .Add("zip", Assets.From(ArchiveTree.From(Resource.FromAssembly(typeof(Suite).Assembly, "Archive.zip"))))
                            .Add("tar", Assets.From(ArchiveTree.From(Resource.FromAssembly(typeof(Suite).Assembly, "Archive.tar.gz"))))
                            .Add("7z", Assets.From(ArchiveTree.From(Resource.FromAssembly(typeof(Suite).Assembly, "Archive.7z"))));

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/zip/SubDir/SubDir/SubFile.txt", "3");
            await host.GetAsync("/tar/SubDir/SubDir/SubFile.txt", "3");
            await host.GetAsync("/7z/SubDir/SubDir/SubFile.txt", "3");
        });

        suite.Add("Pages", async engine =>
        {
            var template = Renderer.From(Resource.FromString("{for book in books:<li>{book.title}</li>}").Build());

            var app = Inline.Create()
                            .Get("/template", async (IRequest request) =>
                            {
                                var books = Value.FromEnumerable([Value.FromDictionary(new Dictionary<Value, Value> { ["title"] = "SPQR" })]);

                                return request.GetPage(await template.RenderAsync(new Dictionary<Value, Value> { ["books"] = books }));
                            })
                            .Get("/server", async (IRequest request) => request.GetPage(await Renderer.Server.RenderAsync("Title", "<p>Styled</p>")));

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/template", "<li>SPQR</li>");
            await host.GetAsync("/server", "<p>Styled</p>");
        });

        suite.Add("Error handling", async engine =>
        {
            var app = Layout.Create()
                            .Add("html", Layout.Create().Add(ErrorHandler.Html()))
                            .Add("throw", Inline.Create().Get(string () => throw new InvalidOperationException("Oh no")));

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/nope", "\"message\":", HttpStatusCode.NotFound);
            await host.GetAsync("/nope", "\"message\":", HttpStatusCode.NotFound, r => r.Headers.Accept.Add(new("application/xml")));
            await host.GetAsync("/throw", "Oh no", HttpStatusCode.InternalServerError);
            await host.GetAsync("/html/nope", "<html", HttpStatusCode.NotFound);
        });
    }

}
