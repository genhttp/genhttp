using GenHTTP.Api.Protocol;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace GenHTTP.Modules.Conversion.Serializers.Yaml;

public sealed class YamlFormat : ISerializationFormat
{
    private const int MaximumDepth = 32;

    // YamlDotNet caches the types it handles, so sharing instances between formats would
    // prevent those types from being unloaded along with their AssemblyLoadContext
    private readonly Lazy<ISerializer> _serializer = new(YamlContent.CreateSerializer);

    private readonly Lazy<IDeserializer> _deserializer = new(() => new DeserializerBuilder().WithCaseInsensitivePropertyMatching().Build());

    #region Functionality

    public ValueTask<object?> DeserializeAsync(Stream stream, Type type)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);

        var parser = BufferedParser.Read(new Parser(reader), MaximumDepth);

        return new(_deserializer.Value.Deserialize(parser, type));
    }

    public ValueTask<IResponseBuilder> SerializeAsync(IRequest request, object response)
    {
        var result = request.Respond()
                            .Content(YamlContent.Rent(response, _serializer.Value));

        return new ValueTask<IResponseBuilder>(result);
    }

    public ValueTask<ReadOnlyMemory<byte>> SerializeAsync(object data)
    {
        return ByteStreamSerialization.SerializeAsync(b =>
        {
            var content = new YamlContent(data, _serializer.Value);

            return content.WriteAsync(b, 8192);
        });
    }

    #endregion

}
