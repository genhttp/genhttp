using System.Runtime.CompilerServices;
using System.Text.Json;
using GenHTTP.Api.Protocol;
using GenHTTP.Modules.Conversion.Serializers;
using GenHTTP.Modules.Conversion.Serializers.Forms;
using GenHTTP.Modules.Conversion.Serializers.Json;
using GenHTTP.Modules.Conversion.Serializers.Xml;
using GenHTTP.Modules.Conversion.Serializers.Yaml;

namespace GenHTTP.Modules.Conversion;

/// <summary>
/// Entry point to configure the formats supported by a webservice
/// resource.
/// </summary>
public static class Serialization
{

    /// <summary>
    /// Returns a registry that will support JSON, XML, YAML and form
    /// serialization and will use JSON as a default format.
    /// </summary>
    /// <remarks>
    /// XML and YAML are not registered if the runtime cannot generate
    /// code (Native AOT). In such applications, JSON needs options with a
    /// source generated resolver and form encoding only writes members that
    /// have not been trimmed.
    /// </remarks>
    public static SerializationBuilder Default(JsonSerializerOptions? jsonOptions = null)
    {
        var builder = new SerializationBuilder().Default(ContentType.ApplicationJson)
                                                .Add(ContentType.ApplicationJson, new JsonFormat(jsonOptions))
                                                .Add(ContentType.ApplicationWwwFormUrlEncoded, new FormFormat());

        if (RuntimeFeature.IsDynamicCodeSupported)
        {
#pragma warning disable IL2026 // still reported to applications that are trimmed without using Native AOT
            var xmlFormat = new XmlFormat();

            builder.Add(ContentType.ApplicationYaml, new YamlFormat())
                   .Add(ContentType.ApplicationXml, xmlFormat)
                   .Add(ContentType.TextXml, xmlFormat);
#pragma warning restore IL2026
        }

        return builder;
    }

    /// <summary>
    /// Returns an empty registry to be customized.
    /// </summary>
    public static SerializationBuilder Empty() => new();

}
