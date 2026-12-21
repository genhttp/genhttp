using System.Net;
using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.IO;

namespace GenHTTP.Testing.Acceptance.Engine;

[TestClass]
public sealed class MethodTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestQueryWithBody(ServerEngine engine)
    {
        await using var host = await TestHost.RunAsync(new QueryEchoHandler(), engine: engine);

        var request = host.GetRequest(method: HttpMethod.Query);

        request.Content = new StringContent("select * where id = 42");

        using var response = await host.GetResponseAsync(request);

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("select * where id = 42", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCustomMethods(ServerEngine engine)
    {
        var result = Inline.Create().On(() => "Hmm, Beer", [new("BREW")]);

        await using var host = await TestHost.RunAsync(result, engine: engine);

        var request = host.GetRequest(method: new HttpMethod("BREW"));

        using var response = await host.GetResponseAsync(request);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    private sealed class QueryEchoHandler : IHandler
    {

        public ValueTask PrepareAsync(IServer server) => ValueTask.CompletedTask;

        public async ValueTask<IResponse?> HandleAsync(IRequest request)
        {
            if (request.Header.Method != RequestMethod.Query)
            {
                throw new ProviderException(ResponseStatus.MethodNotAllowed, "Only QUERY is supported");
            }

            var body = request.GetBody();

            if (body == null)
            {
                throw new ProviderException(ResponseStatus.BadRequest, "Query expected in request body");
            }

            var query = await body.AsMemoryAsync();

            return request.Respond()
                          .Content(query.ToArray(), ContentType.TextPlain)
                          .Build();
        }

    }

}
