using System.Diagnostics.CodeAnalysis;
using System.Xml.Serialization;

using GenHTTP.Api.Protocol;

namespace GenHTTP.Modules.Conversion.Serializers.Xml;

[RequiresDynamicCode("XML serialization needs to generate code at runtime.")]
[RequiresUnreferencedCode("XML serialization accesses the members of the serialized types via reflection.")]
public sealed class XmlFormat : ISerializationFormat
{

    public ValueTask<object?> DeserializeAsync(Stream stream, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type)
    {
        var result = new XmlSerializer(type).Deserialize(stream);

        return new ValueTask<object?>(result);
    }

    public ValueTask<IResponseBuilder> SerializeAsync(IRequest request, object response)
    {
        var serializer = new XmlSerializer(response.GetType());

        var result = request.Respond()
                            .Content(XmlContent.Rent(response, serializer));

        return new ValueTask<IResponseBuilder>(result);
    }

    public ValueTask<ReadOnlyMemory<byte>> SerializeAsync(object data)
    {
        return ByteStreamSerialization.SerializeAsync(b =>
        {
            var serializer = new XmlSerializer(data.GetType());

            serializer.Serialize(b, data);

            return ValueTask.CompletedTask;
        });
    }

}
