using System.Net;

using GenHTTP.Api.Infrastructure;

using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.Reflection;
using GenHTTP.Modules.Webservices;

using GenHTTP.Testing.Acceptance.Engine;

namespace GenHTTP.Testing.Acceptance.Modules.Reflection;

[TestClass]
public sealed class OptionalBodyTests : WireTest
{

    #region Supporting data structures

    public sealed record MergeRequest(bool Deploy);

    public sealed class MergeResource
    {

        [ResourceMethod(Method.Post, "nullable")]
        public string Nullable(MergeRequest? request) => Describe(request);

        [ResourceMethod(Method.Post, "default")]
        public string Default(string branch, MergeRequest? request = null) => $"{branch}: {Describe(request)}";

        [ResourceMethod(Method.Post, "required")]
        public string Required(MergeRequest request) => Describe(request);

        [ResourceMethod(Method.Post, "simple")]
        public string Simple([FromBody] int retries = 3) => $"{retries} retries";

        [ResourceMethod(Method.Post, "stream")]
        public string Streamed(Stream? log) => (log == null) ? "no log" : "log";

        private static string Describe(MergeRequest? request) => (request == null) ? "no request" : $"deploy = {request.Deploy}";

    }

    #endregion

    #region Tests

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestBodyCanBeOmitted(ServerEngine engine, ExecutionMode mode)
    {
        await using var host = await RunAsync(engine, mode);

        AssertX.Contains("no request", await PostWithoutBodyAsync(host, "/merge/nullable"));
        AssertX.Contains("main: no request", await PostWithoutBodyAsync(host, "/merge/default?branch=main"));
        AssertX.Contains("3 retries", await PostWithoutBodyAsync(host, "/merge/simple"));
        AssertX.Contains("no log", await PostWithoutBodyAsync(host, "/merge/stream"));
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestEmptyBodyIsTreatedAsMissing(ServerEngine engine, ExecutionMode mode)
    {
        await using var host = await RunAsync(engine, mode);

        // there is nothing to deserialize, so the content type does not matter
        await AssertPostAsync(host, "/merge/nullable", new StringContent(string.Empty, null, "text/plain"), HttpStatusCode.OK, "no request");
        await AssertPostAsync(host, "/merge/default?branch=main", null, HttpStatusCode.OK, "main: no request");
        await AssertPostAsync(host, "/merge/simple", null, HttpStatusCode.OK, "3 retries");
        await AssertPostAsync(host, "/merge/stream", null, HttpStatusCode.OK, "no log");
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestOptionalBodyIsRead(ServerEngine engine, ExecutionMode mode)
    {
        await using var host = await RunAsync(engine, mode);

        await AssertPostAsync(host, "/merge/nullable", new StringContent("{\"deploy\":true}", null, "application/json"), HttpStatusCode.OK, "deploy = True");
        await AssertPostAsync(host, "/merge/default?branch=main", new StringContent("{\"deploy\":true}", null, "application/json"), HttpStatusCode.OK, "main: deploy = True");
        await AssertPostAsync(host, "/merge/simple", new StringContent("5", null, "text/plain"), HttpStatusCode.OK, "5 retries");
        await AssertPostAsync(host, "/merge/stream", new StringContent("done", null, "text/plain"), HttpStatusCode.OK, "log");
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestOptionalBodyIsStillValidated(ServerEngine engine, ExecutionMode mode)
    {
        await using var host = await RunAsync(engine, mode);

        await AssertPostAsync(host, "/merge/nullable", new StringContent("{", null, "application/json"), HttpStatusCode.BadRequest);
        await AssertPostAsync(host, "/merge/nullable", new StringContent("true", null, "text/plain"), HttpStatusCode.UnsupportedMediaType);
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestRequiredBodyCannotBeOmitted(ServerEngine engine, ExecutionMode mode)
    {
        await using var host = await RunAsync(engine, mode);

        AssertX.Contains("400 Bad Request", await PostWithoutBodyAsync(host, "/merge/required"));

        await AssertPostAsync(host, "/merge/required", null, HttpStatusCode.BadRequest);
    }

    #endregion

    #region Helpers

    private static Task<TestHost> RunAsync(ServerEngine engine, ExecutionMode mode)
    {
        var app = Layout.Create()
                        .AddService<MergeResource>("merge", mode: mode);

        return TestHost.RunAsync(app, engine: engine);
    }

    /// <summary>
    /// Sends a request with neither a Content-Length nor a Transfer-Encoding
    /// header (HttpClient always adds a Content-Length to POST requests).
    /// </summary>
    private static ValueTask<string> PostWithoutBodyAsync(TestHost host, string path) => SendAsync(host, w =>
    {
        w.Write($"POST {path} HTTP/1.1{NL}");
        w.Write($"Host: localhost{NL}");
        w.Write($"Connection: close{NL}");
        w.Write(NL);
    });

    private static async Task AssertPostAsync(TestHost host, string path, HttpContent? content, HttpStatusCode status, string? expected = null)
    {
        var request = host.GetRequest(path, HttpMethod.Post);

        request.Content = content;

        using var response = await host.GetResponseAsync(request);

        await response.AssertStatusAsync(status);

        if (expected != null)
        {
            Assert.AreEqual(expected, await response.GetContentAsync());
        }
    }

    #endregion

}
