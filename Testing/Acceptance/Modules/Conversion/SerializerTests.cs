using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Conversion;
using GenHTTP.Modules.Conversion.Serializers.Json;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Reflection;

namespace GenHTTP.Testing.Acceptance.Modules.Conversion;

[TestClass]
public class SerializerTests
{

    #region Supporting data structures

    public record MyType(string StringValue, int IntValue);

    public sealed class XmlEntity
    {
        public string Name { get; set; } = string.Empty;
    }

    public sealed class BrokenType
    {

        public string Valid => "valid";

        public string Broken => throw new InvalidOperationException("Cannot be serialized");

    }

    #endregion

    #region Tests

    [TestMethod]
    public async Task TestCustomJsonOptions()
    {
        var options = new JsonSerializerOptions()
        {
            WriteIndented = false
        };

        var serialization = Serialization.Default(jsonOptions: options);

        var api = Inline.Create()
                        .Get(() => new MyType("123", 456))
                        .Serializers(serialization);

        await using var host = await TestHost.RunAsync(api);

        using var response = await host.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.OK);

        AssertX.DoesNotContain("\n", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestJsonResponseAfterSerializationFailure(ServerEngine engine, ExecutionMode mode)
    {
        var api = Inline.Create()
                        .Get("broken", () => new BrokenType())
                        .Get("valid", () => new MyType("123", 456))
                        .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(api, defaults: false, engine: engine);

        try
        {
            using var _ = await host.GetResponseAsync("/broken");
        }
        catch (HttpRequestException)
        {
            // depending on the engine, the connection is aborted or the body stays empty
        }

        using var response = await host.GetResponseAsync("/valid");

        await response.AssertStatusAsync(HttpStatusCode.OK);

        Assert.AreEqual("{\"stringValue\":\"123\",\"intValue\":456}", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestStructuredSyntaxSuffixDeserialization(ServerEngine engine, ExecutionMode mode)
    {
        var api = Inline.Create()
                        .Post("json", (MyType body) => body)
                        .Post("xml", (XmlEntity body) => body.Name)
                        .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(api, engine: engine);

        foreach (var mediaType in new[] { "application/vnd.api+json", "application/problem+json; charset=utf-8", "application/a+b+JSON" })
        {
            using var request = host.GetRequest("/json", HttpMethod.Post);
            request.Content = new StringContent("{\"stringValue\":\"Bob\",\"intValue\":42}", Encoding.UTF8);
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(mediaType);

            using var response = await host.GetResponseAsync(request);

            await response.AssertStatusAsync(HttpStatusCode.OK);
            Assert.AreEqual("{\"stringValue\":\"Bob\",\"intValue\":42}", await response.GetContentAsync());
        }

        using var xmlRequest = host.GetRequest("/xml", HttpMethod.Post);
        xmlRequest.Content = new StringContent("<XmlEntity><Name>Bob</Name></XmlEntity>", Encoding.UTF8, "application/atom+xml");

        using var xmlResponse = await host.GetResponseAsync(xmlRequest);

        await xmlResponse.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Bob", await xmlResponse.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestExactContentTypeTakesPrecedenceOverSuffix(ServerEngine engine, ExecutionMode mode)
    {
        var customOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = false,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };

        var serialization = Serialization.Default()
                                         .Add(new ContentType("application/problem+json"), new JsonFormat(customOptions));

        var api = Inline.Create()
                        .Post((MyType body) => body)
                        .Serializers(serialization)
                        .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(api, engine: engine);

        // Exact registered format expects snake_case properties
        using var exactRequest = host.GetRequest("/", HttpMethod.Post);
        exactRequest.Content = new StringContent("{\"string_value\":\"Exact\",\"int_value\":7}", Encoding.UTF8, "application/problem+json");

        using var exactResponse = await host.GetResponseAsync(exactRequest);

        await exactResponse.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("{\"stringValue\":\"Exact\",\"intValue\":7}", await exactResponse.GetContentAsync());

        // Unregistered +json type still falls back to application/json (camelCase)
        using var suffixRequest = host.GetRequest("/", HttpMethod.Post);
        suffixRequest.Content = new StringContent("{\"stringValue\":\"Suffix\",\"intValue\":9}", Encoding.UTF8, "application/vnd.api+json");

        using var suffixResponse = await host.GetResponseAsync(suffixRequest);

        await suffixResponse.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("{\"stringValue\":\"Suffix\",\"intValue\":9}", await suffixResponse.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestUnsupportedStructuredSyntaxSuffix(ServerEngine engine, ExecutionMode mode)
    {
        var api = Inline.Create()
                        .Post((MyType body) => body)
                        .ExecutionMode(mode);

        await using var host = await TestHost.RunAsync(api, engine: engine);

        foreach (var mediaType in new[] { "application/vnd.api+unknown", "application/+json", "application/json+" })
        {
            using var request = host.GetRequest("/", HttpMethod.Post);
            request.Content = new StringContent("{\"stringValue\":\"Bob\",\"intValue\":42}", Encoding.UTF8);
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(mediaType);

            using var response = await host.GetResponseAsync(request);

            await response.AssertStatusAsync(HttpStatusCode.UnsupportedMediaType);
        }
    }

    #endregion

}
