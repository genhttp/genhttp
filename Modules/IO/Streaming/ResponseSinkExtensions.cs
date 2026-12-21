using System.Buffers;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

namespace GenHTTP.Modules.IO.Streaming;

internal static class ResponseSinkExtensions
{

    /// <summary>
    /// The amount of data written to a sink before it is flushed.
    /// </summary>
    /// <remarks>
    /// Leaves room for the response headers in the first write buffer, so
    /// headers and the first piece of the body share one buffer.
    /// </remarks>
    internal const int FlushThreshold = BufferSize.Write - 8 * 1024;

    /// <summary>
    /// Writes the given data to the sink, flushing once
    /// <see cref="FlushThreshold"/> bytes have been written.
    /// </summary>
    /// <remarks>
    /// Data below the threshold is written as a whole, so it is sent together
    /// with the response headers. Larger data is copied into whatever buffer
    /// the sink offers and is never held in the connection's buffers as a
    /// whole, so many clients downloading at once do not hold the full body each.
    /// </remarks>
    internal static ValueTask WriteAsync(this IResponseSink sink, ReadOnlyMemory<byte> content)
    {
        if (content.Length <= FlushThreshold)
        {
            sink.Writer.Write(content.Span);
            return ValueTask.CompletedTask;
        }

        return WritePiecewiseAsync(sink, content);
    }

    private static async ValueTask WritePiecewiseAsync(IResponseSink sink, ReadOnlyMemory<byte> content)
    {
        var writer = sink.Writer;

        var unflushed = 0;

        while (true)
        {
            var span = writer.GetSpan();

            var length = Math.Min(span.Length, content.Length);

            content.Span[..length].CopyTo(span);

            writer.Advance(length);

            content = content[length..];

            if (content.IsEmpty)
            {
                return;
            }

            unflushed += length;

            if (unflushed >= FlushThreshold)
            {
                await sink.FlushAsync();

                unflushed = 0;
            }
        }
    }

}
