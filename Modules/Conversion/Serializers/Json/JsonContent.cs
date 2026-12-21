using System.Buffers;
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

    // Stands in for the options of a pooled instance that is not in use (JsonSerializerOptions.Default needs reflection)
    private static readonly JsonSerializerOptions PlainOptions = new();

    [ThreadStatic]
    private static Utf8JsonWriter? _cachedWriter;

    #region Get-/Setters

    public ulong? Length => null;

    public ContentType? Type => ContentType.ApplicationJson;

    public ReadOnlyMemory<byte>? Encoding => null;

    private object Data { get; set; }

    private JsonSerializerOptions SerializerOptions { get; set; }

    #endregion
    
    #region Initialization

    public JsonContent(object data, JsonSerializerOptions serializerOptions)
    {
        Data = data;
        SerializerOptions = serializerOptions;
    }

    internal static JsonContent Rent(object data, JsonSerializerOptions serializerOptions)
    {
        var content = FromPool(static () => new JsonContent(NoData, PlainOptions));

        content.Data = data;
        content.SerializerOptions = serializerOptions;

        return content;
    }

    #endregion

    #region Functionality

    public ValueTask<ulong?> CalculateChecksumAsync() => new((ulong)Data.GetHashCode());

    public async ValueTask WriteAsync(Stream target, uint bufferSize)
    {
        await JsonSerializer.SerializeAsync(target, Data, Data.GetType(), SerializerOptions);
    }

    public ValueTask WriteAsync(IResponseSink sink)
    {
        var writer = RentWriter(sink.Writer);

        try
        {
            if (JsonSerializer.IsReflectionEnabledByDefault)
            {
                JsonSerializer.Serialize(writer, Data, SerializerOptions);
            }
            else
                SerializeUsingTypeInfo(writer);
        }
        finally
        {
            ReturnWriter(writer);
        }

        return default;
    }

    // used instead of reflection if that is not available (Native AOT), so the options need a source generated resolver
    internal void SerializeUsingTypeInfo(Utf8JsonWriter writer) => JsonSerializer.Serialize(writer, Data, SerializerOptions.GetTypeInfo(Data.GetType()));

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
        SerializerOptions = PlainOptions;
    }

    #endregion

}
