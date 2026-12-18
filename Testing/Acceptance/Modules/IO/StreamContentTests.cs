using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.IO;

using GenHTTP.Testing.Acceptance.Utilities;

namespace GenHTTP.Testing.Acceptance.Modules.IO;

[TestClass]
public sealed class StreamContentTests
{

    /// <summary>
    /// As a client, I want to receive the beginning of a stream before
    /// the server has read it to the end.
    /// </summary>
    [TestMethod]
    [MultiEngineTest]
    public async Task TestStreamIsSentWhileItIsRead(ServerEngine engine)
    {
        using var source = new GatedStream("Hello"u8.ToArray(), " World"u8.ToArray());

        var handler = Handler.From(r => r.Respond().Content(source, ContentType.TextPlain).Build());

        await using var host = await TestHost.RunAsync(handler, defaults: false, engine: engine);

        CollectionAssert.AreEqual("Hello World"u8.ToArray(), await source.ReceiveAsync(host.GetRequest()));
    }

}
