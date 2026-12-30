using System.Net;
using System.Net.Http.Headers;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.Practices;
using GenHTTP.Modules.Security;

namespace GenHTTP.Testing.Acceptance.Modules.Security;

[TestClass]
public sealed class ExtensionTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task ServerCanBeHardened(ServerEngine engine)
    {
        await using var runner = new TestHost(Layout.Create().Build(), serverEngine: engine);

        await runner.Host.Handler(Content.From(Resource.FromString("Hello Eve!")))
              .Harden()
              .StartAsync();

        using var response = await runner.GetResponseAsync();

        Assert.AreEqual("nosniff", response.GetHeader("X-Content-Type-Options"));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestOptionalPracticesCanBeEnabled(ServerEngine engine)
    {
        await using var runner = new TestHost(Content.From(Resource.FromString("0123456789")).Build(), defaults: false, serverEngine: engine);

        await runner.Host.Defaults(rangeSupport: true, preventSniffing: true).StartAsync();

        var request = runner.GetRequest();
        request.Headers.Range = new RangeHeaderValue(2, 4);

        using var response = await runner.GetResponseAsync(request);

        await response.AssertStatusAsync(HttpStatusCode.PartialContent);

        Assert.AreEqual("234", await response.GetContentAsync());
        Assert.AreEqual("nosniff", response.GetHeader("X-Content-Type-Options"));
    }

}
