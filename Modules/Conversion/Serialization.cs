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
    /// serialization and will use JSON as a default format. The
    /// reflection-based formats (XML, YAML and forms) are not registered
    /// if the runtime cannot generate code (Native AOT), so that
    /// applications compiled that way only offer JSON.
    /// </summary>
    public static SerializationBuilder Default(JsonSerializerOptions? jsonOptions = null)
    {
        var builder = new SerializationBuilder().Default(ContentType.ApplicationJson)
                                                .Add(ContentType.ApplicationJson, new JsonFormat(jsonOptions));

        if (RuntimeFeature.IsDynamicCodeSupported)
        {
            var xmlFormat = new XmlFormat();

            builder.Add(ContentType.ApplicationYaml, new YamlFormat())
                   .Add(ContentType.ApplicationWwwFormUrlEncoded, new FormFormat())
                   .Add(ContentType.ApplicationXml, xmlFormat)
                   .Add(ContentType.TextXml, xmlFormat);
        }

        return builder;
    }

    /// <summary>
    /// Returns an empty registry to be customized.
    /// </summary>
    public static SerializationBuilder Empty() => new();

}
