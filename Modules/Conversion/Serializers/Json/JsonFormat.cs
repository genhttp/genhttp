using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using GenHTTP.Api.Protocol;

namespace GenHTTP.Modules.Conversion.Serializers.Json;

public sealed class JsonFormat : ISerializationFormat
{
    private static readonly JsonSerializerOptions DefaultOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    #region Get-/Setters

    public JsonSerializerOptions Options { get; }

    #endregion

    #region Initialization

    public JsonFormat(JsonSerializerOptions? options = null)
    {
        Options = options ?? CreateIsolatedOptions();
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Only used if reflection based serialization is enabled")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Only used if reflection based serialization is enabled")]
    private static JsonSerializerOptions CreateIsolatedOptions()
    {
        var options = GetDefaultOptions();

        if (JsonSerializer.IsReflectionEnabledByDefault)
        {
            // System.Text.Json shares metadata between equal options, which would prevent the
            // serialized types from being unloaded along with their AssemblyLoadContext
            options.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
        }

        return options;
    }

    #endregion

    #region Functionality

    /// <summary>
    /// Creates a copy of the default serializer settings that can be used
    /// for further customization.
    /// </summary>
    /// <returns>The cloned JSON serializer options</returns>
    public static JsonSerializerOptions GetDefaultOptions() => new(DefaultOptions);

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Uses the resolver of the given options, applications without reflection need to provide a source generated one")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Uses the resolver of the given options, applications without reflection need to provide a source generated one")]
    public ValueTask<object?> DeserializeAsync(Stream stream, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type) => JsonSerializer.DeserializeAsync(stream, type, Options);

    public ValueTask<IResponseBuilder> SerializeAsync(IRequest request, object response)
    {
        var result = request.Respond()
                            .Content(JsonContent.Rent(response, Options));

        return new ValueTask<IResponseBuilder>(result);
    }

    public ValueTask<ReadOnlyMemory<byte>> SerializeAsync(object data)
    {
        return ByteStreamSerialization.SerializeAsync(b =>
        {
            var content = new JsonContent(data, Options);

            return content.WriteAsync(b, 16384);
        });
    }

    #endregion

}
