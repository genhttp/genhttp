using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using GenHTTP.Api.Protocol;
using GenHTTP.Modules.IO.Pooling;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace GenHTTP.Modules.Conversion.Serializers.Yaml;

[RequiresDynamicCode("YAML serialization needs to generate code at runtime.")]
[RequiresUnreferencedCode("YAML serialization accesses the members of the serialized types via reflection.")]
public sealed class YamlContent : PooledContent<YamlContent>, IResponseContent
{
    private static readonly ISerializer DefaultSerializer = CreateSerializer();

    private static readonly Encoding TextEncoding = System.Text.Encoding.UTF8;

    private static readonly object NoData = new();

    #region Get-/Setters

    public ulong? Length => null;

    public ContentType? Type => ContentType.ApplicationYaml;

    public ReadOnlyMemory<byte>? Encoding => null;

    public object Data { get; private set; }

    private ISerializer Serializer { get; set; }

    #endregion

    #region Initialization

    public YamlContent(object data) : this(data, DefaultSerializer) { }

    internal YamlContent(object data, ISerializer serializer)
    {
        Data = data;
        Serializer = serializer;
    }

    internal static YamlContent Rent(object data, ISerializer serializer)
    {
        var content = FromPool(static () => new YamlContent(NoData));

        content.Data = data;
        content.Serializer = serializer;

        return content;
    }

    internal static ISerializer CreateSerializer() => new SerializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).Build();

    #endregion

    #region Functionality

    public ValueTask<ulong?> CalculateChecksumAsync() => new((ulong)Data.GetHashCode());

    public ValueTask WriteAsync(Stream target, uint bufferSize)
        => target.WriteAsync(TextEncoding.GetBytes(Serializer.Serialize(Data)));

    public ValueTask WriteAsync(IResponseSink sink)
    {
        sink.Writer.Write(TextEncoding.GetBytes(Serializer.Serialize(Data)));
        return default;
    }

    protected override void Reset()
    {
        Data = NoData;
        Serializer = DefaultSerializer;
    }

    #endregion

}
