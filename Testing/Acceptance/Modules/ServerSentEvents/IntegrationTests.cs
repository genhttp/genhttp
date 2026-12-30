using System.Net;
using System.Text.Json;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Conversion;
using GenHTTP.Modules.ServerSentEvents;
using GenHTTP.Testing.Acceptance.Utilities;

namespace GenHTTP.Testing.Acceptance.Modules.ServerSentEvents;

[TestClass]
public sealed class IntegrationTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCustomSerialization(ServerEngine engine)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            WriteIndented = true
        };

        var source = EventSource.Create()
                                .Serialization(options)
                                .Generator(async c => await c.DataAsync(new { FirstName = "Jane", LastName = "Doe" }));

        await using var host = await TestHost.RunAsync(source, engine: engine);

        using var response = await host.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("data: {\"first_name\":\"Jane\",\"last_name\":\"Doe\"}\n\n", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCustomFormatting(ServerEngine engine)
    {
        var source = EventSource.Create()
                                .Formatting(Formatting.Empty())
                                .Generator(async c => await c.DataAsync(DateOnly.MaxValue));

        await using var host = await TestHost.RunAsync(source, engine: engine);

        using var response = await host.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("data: \"9999-12-31\"\n\n", await response.GetContentAsync());
    }

    [TestMethod]
    public void TestConcernChaining() => Chain.Works(EventSource.Create().Generator(_ => new()));

}
