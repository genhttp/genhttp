using System.Text.Json;
using System.Text.Json.Serialization;

using GenHTTP.Modules.Conversion;
using GenHTTP.Modules.Conversion.Serializers;
using GenHTTP.Modules.Conversion.Serializers.Json;

namespace GenHTTP.Testing.NativeAot;

public enum Genre { Fantasy, History }

public sealed record Book(int Id, string Title, Genre? Genre = null);

[JsonSerializable(typeof(Book))]
[JsonSerializable(typeof(List<Book>))]
public sealed partial class AppJsonContext : JsonSerializerContext;

internal static class App
{

    internal static SerializationBuilder Serializers() => Serialization.Default(JsonOptions());

    internal static JsonSerializerOptions JsonOptions()
    {
        var options = JsonFormat.GetDefaultOptions();

        options.TypeInfoResolverChain.Add(AppJsonContext.Default);

        return options;
    }

}
