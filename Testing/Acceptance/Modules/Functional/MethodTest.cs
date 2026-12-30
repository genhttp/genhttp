using System.Net;
using System.Net.Http.Headers;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Reflection;

namespace GenHTTP.Testing.Acceptance.Modules.Functional;

[TestClass]
public class MethodTest
{

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestAnyMethod(ServerEngine engine, ExecutionMode mode)
    {
        var app = Inline.Create()
                        .Any((List<int> data) => data.Count)
                        .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(app, engine: engine);

        foreach (var method in new[]
                 {
                     HttpMethod.Post, HttpMethod.Put, HttpMethod.Query
                 })
        {
            var request = host.GetRequest(method: method);

            request.Content = new StringContent("[ 1, 2 ]");
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/json");

            using var response = await host.GetResponseAsync(request);

            await response.AssertStatusAsync(HttpStatusCode.OK);

            Assert.AreEqual("2", await response.GetContentAsync());
        }
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestQuery(ServerEngine engine, ExecutionMode mode)
    {
        var app = Inline.Create()
                        .Query((List<int> filter) => filter.Where(n => n > 1).Sum())
                        .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(app, engine: engine);

        var request = host.GetRequest(method: HttpMethod.Query);

        request.Content = new StringContent("[ 1, 2, 3 ]");
        request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/json");

        using var response = await host.GetResponseAsync(request);

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("5", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestDelete(ServerEngine engine, ExecutionMode mode)
    {
        var app = Inline.Create()
                        .Delete(() => { })
                        .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(app, engine: engine);

        var request = host.GetRequest(method: HttpMethod.Delete);

        using var response = await host.GetResponseAsync(request);

        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestHead(ServerEngine engine, ExecutionMode mode)
    {
        var app = Inline.Create()
                        .Head(() => "42")
                        .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(app, engine: engine);

        var request = host.GetRequest(method: HttpMethod.Head);

        using var response = await host.GetResponseAsync(request);

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("2", response.GetContentHeader("Content-Length"));
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestResourceWithSeveralMethods(ServerEngine engine, ExecutionMode mode)
    {
        var app = Inline.Create()
                        .Head("/files/:id", (int id) => new string('x', id))
                        .Delete("/files/:id", (int id) => $"Deleted {id}")
                        .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(app, engine: engine);

        using var head = await host.GetResponseAsync(host.GetRequest("/files/12", HttpMethod.Head));

        await head.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("12", head.GetContentHeader("Content-Length"));

        using var delete = await host.GetResponseAsync(host.GetRequest("/files/12", HttpMethod.Delete));

        await delete.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Deleted 12", await delete.GetContentAsync());

        using var other = await host.GetResponseAsync(host.GetRequest("/files/12", HttpMethod.Get));

        await other.AssertStatusAsync(HttpStatusCode.MethodNotAllowed);
    }

}
