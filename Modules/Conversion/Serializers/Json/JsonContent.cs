using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

using GenHTTP.Api.Protocol;

using GenHTTP.Modules.IO.Pooling;

namespace GenHTTP.Modules.Conversion.Serializers.Json;

public sealed class JsonContent : PooledContent<JsonContent>, IResponseContent
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        SkipValidation = true
    };

    // Utf8JsonWriter.Reset() keeps the previous output, so the cached writer is pointed here instead
    private static readonly IBufferWriter<byte> Detached = new ArrayBufferWriter<byte>();

    private static readonly object NoData = new();

    [ThreadStatic]
    private static Utf8JsonWriter? _cachedWriter;

    #region Get-/Setters

    public ulong? Length => null;

    public ContentType? Type => ContentType.ApplicationJson;

    public ReadOnlyMemory<byte>? Encoding => null;

    private object Data { get; set; }

    private JsonSerializerOptions? SerializerOptions { get; set; }

    #endregion
    
    #region Initialization

    public JsonContent(object data, JsonSerializerOptions serializerOptions)
    {
        Data = data;
        SerializerOptions = serializerOptions;
    }

    private JsonContent()
    {
        Data = NoData;
    }

    internal static JsonContent Rent(object data, JsonSerializerOptions serializerOptions)
    {
        var content = FromPool(static () => new JsonContent());

        content.Data = data;
        content.SerializerOptions = serializerOptions;

        return content;
    }

    #endregion

    #region Functionality

    public ValueTask<ulong?> CalculateChecksumAsync() => new((ulong)Data.GetHashCode());

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Uses the resolver of the given options, applications without reflection need to provide a source generated one")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Uses the resolver of the given options, applications without reflection need to provide a source generated one")]
    public async ValueTask WriteAsync(Stream target, uint bufferSize)
    {
        await JsonSerializer.SerializeAsync(target, Data, Data.GetType(), SerializerOptions);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Uses the resolver of the given options, applications without reflection need to provide a source generated one")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Uses the resolver of the given options, applications without reflection need to provide a source generated one")]
    public ValueTask WriteAsync(IResponseSink sink)
    {
        var writer = RentWriter(sink.Writer);

        try
        {
            JsonSerializer.Serialize(writer, Data, SerializerOptions);
        }
        finally
        {
            ReturnWriter(writer);
        }

        return default;
    }

    private static Utf8JsonWriter RentWriter(IBufferWriter<byte> output)
    {
        var writer = _cachedWriter;

        if (writer == null)
        {
            return new Utf8JsonWriter(output, WriterOptions);
        }

        _cachedWriter = null;

        writer.Reset(output);

        return writer;
    }

    private static void ReturnWriter(Utf8JsonWriter writer)
    {
        writer.Reset(Detached);

        _cachedWriter = writer;
    }

    protected override void Reset()
    {
        Data = NoData;
        SerializerOptions = null;
    }

    #endregion

}
