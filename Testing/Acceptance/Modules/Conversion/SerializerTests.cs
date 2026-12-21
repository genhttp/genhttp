using System.Buffers;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Conversion;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Reflection;

namespace GenHTTP.Testing.Acceptance.Modules.Conversion;

[TestClass]
public partial class SerializerTests
{

    #region Supporting data structures

    public record MyType(string StringValue, int IntValue);

    public sealed class BrokenType
    {

        public string Valid => "valid";

        public string Broken => throw new InvalidOperationException("Cannot be serialized");

    }

    [JsonSerializable(typeof(MyType))]
    public partial class MyJsonContext : JsonSerializerContext;

    private static string SerializeUsingTypeInfo(GenHTTP.Modules.Conversion.Serializers.Json.JsonContent content)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer))
        {
            content.SerializeUsingTypeInfo(writer);
        }

        return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    #endregion

    #region Tests

    [TestMethod]
    public void TestDefaultRegistryOffersAllFormatsWhereCodeCanBeGenerated()
    {
        var formats = Serialization.Default().Build().Formats;

        foreach (var type in new[] { ContentType.ApplicationJson, ContentType.ApplicationYaml, ContentType.ApplicationWwwFormUrlEncoded, ContentType.ApplicationXml, ContentType.TextXml })
        {
            Assert.IsTrue(formats.ContainsKey(type), $"{type} should be registered");
        }
    }

    /// <summary>
    /// Without reflection (Native AOT) the options need a source generated resolver
    /// and the content is written using the type information it provides.
    /// </summary>
    [TestMethod]
    public void TestJsonContentWithoutReflection()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            TypeInfoResolver = MyJsonContext.Default
        };

        var json = SerializeUsingTypeInfo(new GenHTTP.Modules.Conversion.Serializers.Json.JsonContent(new MyType("abc", 42), options));

        Assert.AreEqual("""{"stringValue":"abc","intValue":42}""", json);
    }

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

    #endregion

}
