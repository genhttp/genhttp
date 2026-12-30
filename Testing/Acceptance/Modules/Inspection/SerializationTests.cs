using System.Net;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Conversion;
using GenHTTP.Modules.Conversion.Serializers.Json;
using GenHTTP.Modules.Inspection;
using GenHTTP.Modules.Layouting;

namespace GenHTTP.Testing.Acceptance.Modules.Inspection;

[TestClass]
public sealed class SerializationTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCustomFormat(ServerEngine engine)
    {
        var serialization = Serialization.Empty()
                                         .Default(ContentType.ApplicationJson)
                                         .Add(ContentType.ApplicationJson, new JsonFormat())
                                         .Build();

        var inspection = Inspector.Create().Serialization(serialization);

        var app = Layout.Create().Add(inspection);

        await using var host = await TestHost.RunAsync(app, engine: engine);

        using var inspected = await host.GetResponseAsync("/one/two?inspect");

        await inspected.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("application/json", inspected.GetContentHeader("Content-Type"));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestYaml(ServerEngine engine)
    {
        var app = Layout.Create().AddInspector();

        await using var host = await TestHost.RunAsync(app, engine: engine);

        var request = host.GetRequest("/one/two?inspect");

        request.Headers.Add("Accept", "application/yaml");

        using var inspected = await host.GetResponseAsync(request);

        await inspected.AssertStatusAsync(HttpStatusCode.OK);

        AssertX.Contains("path: /one/two", await inspected.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestNoFormats(ServerEngine engine)
    {
        var serialization = Serialization.Empty()
                                         .Default(ContentType.AudioMp4)
                                         .Build();

        var inspection = Inspector.Create().Serialization(serialization);

        var app = Layout.Create().Add(inspection);

        await using var host = await TestHost.RunAsync(app, engine: engine);

        using var inspected = await host.GetResponseAsync("/one/two?inspect");

        await inspected.AssertStatusAsync(HttpStatusCode.UnsupportedMediaType);
    }

}
