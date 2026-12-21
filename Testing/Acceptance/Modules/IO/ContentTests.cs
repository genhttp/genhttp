using System.Net;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.IO;

namespace GenHTTP.Testing.Acceptance.Modules.IO;

[TestClass]
public sealed class ContentTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestContent(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(Content.From(Resource.FromString("Hello World!")), engine: engine);

        using var response = await runner.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Hello World!", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestContentIgnoresRouting(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(Content.From(Resource.FromString("Hello World!")), engine: engine);

        using var response = await runner.GetResponseAsync("/some/path");

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestLargeStringResourceIsServedCompletely(ServerEngine engine)
    {
        var text = string.Concat(Enumerable.Range(0, 30_000).Select(i => $"Line {i}\n"));

        await using var runner = await TestHost.RunAsync(Content.From(Resource.FromString(text)), defaults: false, engine: engine);

        using var response = await runner.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual(text, await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestLargeMemoryIsServedCompletely(ServerEngine engine)
    {
        var data = new byte[1024 * 1024 + 100];
        new Random(42).NextBytes(data);

        ReadOnlyMemory<byte> slice = data.AsMemory(100);

        var handler = Handler.From(r => r.Respond().Content(slice).Build());

        await using var runner = await TestHost.RunAsync(handler, defaults: false, engine: engine);

        using var response = await runner.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.OK);

        var body = await response.Content.ReadAsByteArrayAsync();

        Assert.IsTrue(slice.Span.SequenceEqual(body), $"{body.Length} of {slice.Length} bytes came back");
    }

}
