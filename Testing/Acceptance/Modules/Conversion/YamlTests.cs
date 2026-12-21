using System.Net;
using System.Net.Http.Headers;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Reflection;

namespace GenHTTP.Testing.Acceptance.Modules.Conversion;

[TestClass]
public sealed class YamlTests
{

    #region Supporting data structures

    public sealed class Report
    {

        public string? StackTrace { get; set; }

    }

    #endregion

    #region Tests

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestCamelCaseKeyIsRead(ServerEngine engine, ExecutionMode mode)
    {
        var inline = Inline.Create()
                           .Post((Report report) => report.StackTrace)
                           .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(inline, engine: engine);

        using var request = host.GetRequest(method: HttpMethod.Post);

        request.Content = new StringContent("stackTrace: at Main", MediaTypeHeaderValue.Parse("application/yaml"));

        using var response = await host.GetResponseAsync(request);

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("at Main", await response.GetContentAsync());
    }

    #endregion

}
