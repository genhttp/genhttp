using System.Net;
using System.Text.RegularExpressions;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.ApiBrowsing;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.OpenApi;

namespace GenHTTP.Testing.Acceptance.Modules.ApiBrowsing;

[TestClass]
public class ApplicationTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestSwagger(ServerEngine engine)
    {
        var app = Layout.Create()
                        .Add(Inline.Create().Get(() => 42))
                        .AddOpenApi()
                        .AddSwaggerUi();

        await using var host = await TestHost.RunAsync(app, engine: engine);

        using var response = await host.GetResponseAsync("/swagger/");

        await response.AssertStatusAsync(HttpStatusCode.OK);

        var content = await response.GetContentAsync();

        AssertX.Contains("Swagger", content);

        await AssertServedLocallyAsync(host, "/swagger/", content);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestRedoc(ServerEngine engine)
    {
        var app = Layout.Create()
                        .Add(Inline.Create().Get(() => 42))
                        .AddOpenApi()
                        .AddRedoc();

        await using var host = await TestHost.RunAsync(app, engine: engine);

        using var response = await host.GetResponseAsync("/redoc/");

        await response.AssertStatusAsync(HttpStatusCode.OK);

        var content = await response.GetContentAsync();

        AssertX.Contains("Redoc", content);
        AssertX.Contains("disable-telemetry=\"true\"", content);
        AssertX.Contains("<script type=\"module\" src=\"./static/redoc-standalone.js\">", content);

        await AssertServedLocallyAsync(host, "/redoc/", content);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestScalar(ServerEngine engine)
    {
        var app = Layout.Create()
                        .Add(Inline.Create().Get(() => 42))
                        .AddOpenApi()
                        .AddScalar();

        await using var host = await TestHost.RunAsync(app, engine: engine);

        using var response = await host.GetResponseAsync("/scalar/");

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("text/html", response.Content.Headers.ContentType?.MediaType);

        var content = await response.GetContentAsync();

        AssertX.Contains("Scalar", content);

        await AssertServedLocallyAsync(host, "/scalar/", content);
    }

    private static readonly Regex PageReference = new("(?:src|href)\\s*=\\s*[\"']([^\"']*)[\"']", RegexOptions.IgnoreCase);

    private static readonly Regex StylesheetReference = new("(?:url\\(|@import)\\s*[\"']?([^\"')\\s;]+)", RegexOptions.IgnoreCase);

    private static readonly Regex OtherHost = new("^(?:[a-z][a-z0-9+.-]*:|//)", RegexOptions.IgnoreCase);

    private static readonly string[] FontHosts = ["fonts.googleapis.com", "fonts.gstatic.com", "fonts.scalar.com"];

    /// <summary>
    /// Checks that a browser page loads its scripts, stylesheets and fonts from the
    /// server only, so that the browsers of visitors do not contact other hosts.
    /// </summary>
    private static async Task AssertServedLocallyAsync(TestHost host, string path, string page)
    {
        var pageUrl = new Uri(host.GetUrl(path));

        foreach (Match match in PageReference.Matches(page))
        {
            var reference = match.Groups[1].Value;

            Assert.IsFalse(OtherHost.IsMatch(reference), $"Page '{path}' references '{reference}'");

            var resourceUrl = new Uri(pageUrl, reference);

            using var response = await host.GetResponseAsync(resourceUrl.PathAndQuery);

            await response.AssertStatusAsync(HttpStatusCode.OK);

            var content = await response.GetContentAsync();

            foreach (var fontHost in FontHosts)
            {
                Assert.IsFalse(content.Contains(fontHost), $"Resource '{resourceUrl.PathAndQuery}' refers to '{fontHost}'");
            }

            if (response.Content.Headers.ContentType?.MediaType == "text/css")
            {
                foreach (Match styleMatch in StylesheetReference.Matches(content))
                {
                    var styleReference = styleMatch.Groups[1].Value;

                    if (!styleReference.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                    {
                        Assert.IsFalse(OtherHost.IsMatch(styleReference), $"Stylesheet '{resourceUrl.PathAndQuery}' references '{styleReference}'");
                    }
                }
            }
        }
    }

}
