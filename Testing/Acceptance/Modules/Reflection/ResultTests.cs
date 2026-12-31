using System.Net;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Reflection;

namespace GenHTTP.Testing.Acceptance.Modules.Reflection;

[TestClass]
public sealed class ResultTests
{

    #region Supporting data structures

    public record MyPayload(string Message);

    #endregion

    #region Tests

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestResponseCanBeModified(ServerEngine engine, ExecutionMode mode)
    {
        var result = new Result<MyPayload>(new MyPayload("Hello World!"))
                     .Status(ResponseStatus.Created)
                     .Connection(Connection.Close)
                     .Header("X-Custom", "Value")
                     .Cookie("Cookie", "Value");

        var inline = Inline.Create()
                           .Get(() => result)
                           .ExecutionMode(mode);

        await using var runner = await TestHost.RunAsync(inline, engine: engine);

        using var response = await runner.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.Created);

        Assert.AreEqual("Value", response.GetHeader("X-Custom"));

        Assert.AreEqual("Cookie=Value", response.GetHeader("Set-Cookie"));

        Assert.AreEqual("close", response.GetHeader("Connection")?.ToLower());
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestGeneratedStreamIsSentFromTheStart(ServerEngine engine, ExecutionMode mode)
    {
        var inline = Inline.Create()
                           .Get(() =>
                           {
                               var stream = new MemoryStream();

                               stream.Write("Hello World!"u8);

                               return stream;
                           })
                           .ExecutionMode(mode);

        await using var runner = await TestHost.RunAsync(inline, engine: engine);

        using var response = await runner.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("Hello World!", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestAsyncResultsCanBeDeclaredAsObject(ServerEngine engine)
    {
        var inline = Inline.Create()
                           .Get("task", object () => Task.FromResult("Hello Task!"))
                           .Get("value-task", object () => ValueTask.FromResult("Hello ValueTask!"))
                           .Get("void", object () => Task.CompletedTask)
                           .Get("sync", object () => "Hello World!")
                           .ExecutionMode(ExecutionMode.Reflection);

        await using var runner = await TestHost.RunAsync(inline, engine: engine);

        using var task = await runner.GetResponseAsync("/task");
        using var valueTask = await runner.GetResponseAsync("/value-task");
        using var nothing = await runner.GetResponseAsync("/void");
        using var sync = await runner.GetResponseAsync("/sync");

        await nothing.AssertStatusAsync(HttpStatusCode.NoContent);

        Assert.AreEqual("\"Hello Task!\"", await task.GetContentAsync());
        Assert.AreEqual("\"Hello ValueTask!\"", await valueTask.GetContentAsync());
        Assert.AreEqual("\"Hello World!\"", await sync.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestStreamsCanBeWrapped(ServerEngine engine, ExecutionMode mode)
    {
        var stream = new MemoryStream("Hello World!"u8.ToArray());

        var inline = Inline.Create()
                           .Get(() => new Result<Stream>(stream).Status(ResponseStatus.Created))
                           .ExecutionMode(mode);

        await using var runner = await TestHost.RunAsync(inline, engine: engine);

        using var response = await runner.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.Created);

        Assert.AreEqual("Hello World!", await response.GetContentAsync());
    }

    #endregion

}
