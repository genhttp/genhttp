using System.Diagnostics.CodeAnalysis;
using System.Xml.Serialization;

using GenHTTP.Api.Protocol;

using GenHTTP.Modules.IO.Pooling;

namespace GenHTTP.Modules.Conversion.Serializers.Xml;

[RequiresDynamicCode("XML serialization needs to generate code at runtime.")]
[RequiresUnreferencedCode("XML serialization accesses the members of the serialized types via reflection.")]
public sealed class XmlContent : PooledContent<XmlContent>, IResponseContent
{
    private static readonly object NoData = new();

    private object _data;
    private XmlSerializer? _serializer;

    #region Initialization

    public XmlContent(object data)
    {
        _data = data;
        _serializer = new XmlSerializer(data.GetType());
    }

    private XmlContent()
    {
        _data = NoData;
    }

    internal static XmlContent Rent(object data, XmlSerializer serializer)
    {
        var content = FromPool(static () => new XmlContent());

        content._data = data;
        content._serializer = serializer;

        return content;
    }

    #endregion

    #region Get-/Setters

    public ulong? Length => null;

    public ContentType? Type => ContentType.TextXml;

    public ReadOnlyMemory<byte>? Encoding => null;

    #endregion

    #region Functionality

    public ValueTask<ulong?> CalculateChecksumAsync() => new((ulong)_data.GetHashCode());

    public ValueTask WriteAsync(IResponseSink sink)
    {
        var target = sink.Stream;

        _serializer!.Serialize(target, _data);

        return new ValueTask();
    }

    protected override void Reset()
    {
        _data = NoData;
        _serializer = null;
    }

    #endregion

}
