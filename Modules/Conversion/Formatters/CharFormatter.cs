using System.Buffers;
using System.Text;

using GenHTTP.Api.Protocol;

using GenHTTP.Modules.IO.Formattable;

namespace GenHTTP.Modules.Conversion.Formatters;

/// <summary>
/// Reads and writes single characters, encoded as UTF-8.
/// </summary>
/// <remarks>
/// Characters that do not fit into a single <see cref="char" />, such as emojis,
/// cannot be read. Use a string to accept them.
/// </remarks>
public sealed class CharFormatter : IFormatter
{

    public bool CanHandle(Type type) => type == typeof(char);

    public object Read(ByteString value, Type type) => Parse(value);

    public T Read<T>(ByteString value) => (T)(object)Parse(value);

    public string Write(object value, Type type) => ((char)value).ToString();

    public IResponseContent GetContent<T>(T value)
    {
        if (value is char c)
        {
            // unlike char, Rune does not throw for unpaired surrogates, so they are replaced as in strings
            return FormattableContent<Rune>.Rent(Rune.TryCreate(c, out var rune) ? rune : Rune.ReplacementChar);
        }

        throw new NotSupportedException();
    }

    private static char Parse(ByteString value)
    {
        var span = value.Bytes.Span;

        if (Rune.DecodeFromUtf8(span, out var rune, out var consumed) == OperationStatus.Done && consumed == span.Length && rune.IsBmp)
        {
            return (char)rune.Value;
        }

        throw new ArgumentException($"Unable to parse '{value}' as a single character");
    }

}
