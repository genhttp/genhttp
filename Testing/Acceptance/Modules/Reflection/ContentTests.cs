using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Reflection;
using System.Net;

namespace GenHTTP.Testing.Acceptance.Modules.Reflection;

[TestClass]
public sealed class ContentTests
{

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestDeserialization(ServerEngine engine, ExecutionMode mode)
    {
        var expectation = new MyType(42);

        var handler = Inline.Create()
                            .Get(() => expectation)
                            .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(handler, engine: engine);

        using var response = await host.GetResponseAsync();

        Assert.AreEqual(expectation, await response.GetContentAsync<MyType>());
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestContentTypeWithWhitespace(ServerEngine engine, ExecutionMode mode)
    {
        var handler = Inline.Create()
                            .Post((MyType value) => value.Id)
                            .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(handler, engine: engine);

        var request = host.GetRequest(method: HttpMethod.Post);

        request.Content = new StringContent("""{"id":42}""");

        request.Content.Headers.Remove("Content-Type");
        request.Content.Headers.TryAddWithoutValidation("Content-Type", "application/json ; charset=utf-8");

        using var response = await host.GetResponseAsync(request);

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("42", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestNull(ServerEngine engine, ExecutionMode mode)
    {
        var handler = Inline.Create()
                            .Get(() => (MyType?)null)
                            .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(handler, engine: engine);

        using var response = await host.GetResponseAsync();

        Assert.IsNull(await response.GetOptionalContentAsync<MyType>());
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestUnsupported(ServerEngine engine, ExecutionMode mode)
    {
        var handler = Inline.Create()
                            .Get(() => new Result<string>("Nah"))
                            .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(handler, engine: engine);

        using var response = await host.GetResponseAsync();

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
        {
            await response.GetOptionalContentAsync<MyType>();
        });
    }

    public record MyType(int Id);
}
