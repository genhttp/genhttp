using GenHTTP.Api.Protocol;

namespace GenHTTP.Modules.Conversion.Serializers;

/// <summary>
/// Registers formats that can be used to serialize and
/// deserialize objects sent to or received from a
/// service oriented handler.
/// </summary>
public sealed class SerializationRegistry
{
    private static readonly ByteString ApplicationType = new("application");

    private readonly ISerializationFormat? _defaultFormat;
    private readonly Dictionary<ByteString, ISerializationFormat> _suffixFormats;

    #region Initialization

    public SerializationRegistry(ContentType defaultType, Dictionary<ContentType, ISerializationFormat> formats)
    {
        Formats = formats;
        _defaultFormat = GetFormat(defaultType);
        _suffixFormats = BuildSuffixFormats(formats);
    }

    private static Dictionary<ByteString, ISerializationFormat> BuildSuffixFormats(Dictionary<ContentType, ISerializationFormat> formats)
    {
        var result = new Dictionary<ByteString, ISerializationFormat>();

        foreach (var (contentType, format) in formats)
        {
            var span = contentType.Bytes.Span;
            var slash = span.IndexOf((byte)'/');

            if (slash <= 0 || slash == span.Length - 1)
            {
                continue;
            }

            var subtype = span[(slash + 1)..];

            if (subtype.IndexOf((byte)'+') >= 0)
            {
                continue;
            }

            var suffix = new ByteString(contentType.Bytes.Slice(slash + 1));

            if (new ByteString(contentType.Bytes[..slash]) == ApplicationType)
            {
                result[suffix] = format;
            }
            else
            {
                result.TryAdd(suffix, format);
            }
        }

        return result;
    }

    #endregion

    #region Get-/Setters

    public IReadOnlyDictionary<ContentType, ISerializationFormat> Formats { get; }

    #endregion

    #region Functionality

    /// <summary>
    /// Analyzes the headers of the given request to determine the format
    /// that should be used to attempt to deserialize the request content.
    /// </summary>
    /// <param name="request">The request to be analyzed</param>
    /// <returns>A serialization format to deserialize the specified content type, or the default one (if any)</returns>
    public ISerializationFormat? GetDeserialization(IRequest request)
    {
        var contentType = request.Header.Headers.GetEntry(KnownHeaders.ContentType);

        if (contentType != null)
        {
            var type = new ContentType(contentType.Value.Bytes).WithoutOptions();

            return GetFormat(type) ?? GetSuffixFormat(type);
        }

        return _defaultFormat;
    }

    /// <summary>
    /// Analyzes the given request to determine the format preference for serialized content
    /// and attempts to provide a format that matches this preference.
    /// </summary>
    /// <param name="request">The request to be analyzed</param>
    /// <param name="accepted">The accept header as sent by the client</param>
    /// <returns>Either a format that can serialize into the requested format or the default format (if any)</returns>
    public ISerializationFormat? GetSerialization(IRequest request, ByteString? accepted)
    {
        if (accepted != null)
        {
            return GetFormat(new ContentType(accepted.Value.Bytes)) ?? _defaultFormat;
        }

        return _defaultFormat;
    }

    /// <summary>
    /// Attempts to provide a format that can be used to serialize and deserialize
    /// the given content type.
    /// </summary>
    /// <param name="contentType">The content type to check for</param>
    /// <returns>Either a format that can serialize into the requested format or the default format (if any)</returns>
    public ISerializationFormat? GetFormat(string? contentType)
    {
        if (contentType != null)
        {
            return GetFormat(new ContentType(contentType));
        }

        return _defaultFormat;
    }

    private ISerializationFormat? GetFormat(ContentType contentType) => Formats.GetValueOrDefault(contentType);

    private ISerializationFormat? GetSuffixFormat(ContentType contentType)
    {
        var span = contentType.Bytes.Span;
        var plus = span.LastIndexOf((byte)'+');

        if (plus < 0 || plus == span.Length - 1)
        {
            return null;
        }

        var slash = span[..plus].IndexOf((byte)'/');

        if (slash <= 0 || plus == slash + 1)
        {
            return null;
        }

        var suffix = new ByteString(contentType.Bytes.Slice(plus + 1));

        return _suffixFormats.GetValueOrDefault(suffix);
    }

    #endregion

}
