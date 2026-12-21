using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.OpenApi;
using GenHTTP.Modules.OpenApi.Discovery;
using OpenApiDocument = NSwag.OpenApiDocument;

namespace GenHTTP.Testing.Acceptance.Modules.OpenApi;

[TestClass]
public class DiscoveryTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestTraversal(ServerEngine engine)
    {
        var api = Layout.Create()
                        .Add("service", Layout.Create().Add(Inline.Create().Get("/method", () => 1)))
                        .Add(Inline.Create().Get("/method2", () => 2))
                        .AddRangeSupport()
                        .Add(ApiDescription.Create());

        var doc = (await api.GetOpenApiAsync(engine)).Document;

        Assert.IsTrue(doc?.Paths.ContainsKey("/service/method") ?? false);
        Assert.IsTrue(doc?.Paths.ContainsKey("/method2") ?? false);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCustomExplorer(ServerEngine engine)
    {
        var discovery = ApiDiscovery.Empty().Add<CustomExplorer>();

        var api = Inline.Create().Add(ApiDescription.With(discovery));

        var doc = (await api.GetOpenApiAsync(engine, false)).Document;

        Assert.AreEqual("Added by explorer", doc?.Servers?.First().Description);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestSamePathWithDifferentMethods(ServerEngine engine)
    {
        var api = Inline.Create()
                        .Get("/method", () => 42)
                        .Put("/method", (int i) => i)
                        .Add(ApiDescription.Create());

        var doc = (await api.GetOpenApiAsync(engine)).Document!;

        Assert.AreEqual(1, doc.Paths?.Count ?? 0);

        var operations = doc.Paths?.First().Value.Operations;

        Assert.AreEqual(2, operations?.Count ?? 0);

        Assert.IsTrue(operations?.ContainsKey(HttpMethod.Get));
        Assert.IsTrue(operations?.ContainsKey(HttpMethod.Put));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestQueryOperationsKeepDocumentValid(ServerEngine engine)
    {
        var api = Inline.Create()
                        .Get("/books", () => new List<string> { "1984" })
                        .Query("/books", (List<string> titles) => titles)
                        .Query("/search", (List<string> titles) => titles)
                        .Add(ApiDescription.Create());

        var doc = (await api.GetOpenApiAsync(engine)).Document!;

        var operations = doc.Paths["/books"].Operations;

        Assert.AreEqual(1, operations?.Count ?? 0);
        Assert.IsTrue(operations?.ContainsKey(HttpMethod.Get));

        Assert.IsFalse(doc.Paths.ContainsKey("/search"));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestAnyKeepsDocumentValid(ServerEngine engine)
    {
        var api = Inline.Create()
                        .Any("/echo", () => 42)
                        .Add(ApiDescription.Create());

        var doc = (await api.GetOpenApiAsync(engine)).Document!;

        var operations = doc.Paths["/echo"].Operations!;

        CollectionAssert.AreEquivalent(new[] { HttpMethod.Delete, HttpMethod.Get, HttpMethod.Options, HttpMethod.Patch, HttpMethod.Post, HttpMethod.Put, HttpMethod.Trace }, operations.Keys.ToArray());
    }

    #region Supporting data structures

    public class CustomExplorer : IApiExplorer
    {

        public bool CanExplore(IHandler handler) => true;

        public ValueTask ExploreAsync(IRequest request, IHandler handler, List<string> path, OpenApiDocument document, SchemaManager schemata, InheritedDocumentation documentation, ApiDiscoveryRegistry registry)
        {
            document.Servers.First().Description = "Added by explorer";

            return ValueTask.CompletedTask;
        }
    }

    #endregion

}
