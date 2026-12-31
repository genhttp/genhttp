using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using GenHTTP.Api.Content;
using GenHTTP.Api.Protocol;
using GenHTTP.Modules.Conversion.Serializers;
using GenHTTP.Modules.Conversion.Serializers.Json;
using GenHTTP.Modules.Conversion.Serializers.Yaml;
using Conv = GenHTTP.Modules.Conversion;

namespace GenHTTP.Modules.Inspection.Concern;

public sealed class InspectionConcernBuilder : IConcernBuilder
{
    private SerializationRegistry? _serialization;

    #region Functionality

    public InspectionConcernBuilder Serialization(SerializationRegistry registry)
    {
        _serialization = registry;
        return this;
    }

    public IConcern Build(IHandler content)
    {
        return new InspectionConcern(content, _serialization ?? GetDefaultSerialization());
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The members of the model are preserved by its JSON context")]
    private static SerializationRegistry GetDefaultSerialization()
    {
        var options = JsonFormat.GetDefaultOptions();

        options.TypeInfoResolver = InspectionContext.Default;

        var builder = Conv.Serialization.Empty()
                          .Default(ContentType.ApplicationJson)
                          .Add(ContentType.ApplicationJson, new JsonFormat(options));

        if (RuntimeFeature.IsDynamicCodeSupported)
        {
            builder.Add(ContentType.ApplicationYaml, new YamlFormat());
        }

        return builder.Build();
    }

    #endregion

}
