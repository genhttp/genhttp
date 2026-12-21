using System.IO.Pipelines;

namespace GenHTTP.Api.Infrastructure;

public static class PipeWriterExtensions
{

    /// <summary>
    /// Flushes the writer and throws a <see cref="ConnectionClosedException"/>
    /// if the client has closed the connection.
    /// </summary>
    /// <param name="writer">The writer to be flushed</param>
    /// <param name="cancellationToken">Cancels waiting for the client to accept the data</param>
    /// <remarks>
    /// A pipe reports a reader that went away as a completed flush, not as an
    /// exception, so a caller that ignores the result keeps writing for nobody.
    /// </remarks>
    /// <exception cref="ConnectionClosedException">Thrown if the client closed the connection</exception>
    /// <example>
    /// <code>
    /// await writer.FlushOrThrowAsync(cancellationToken);
    /// </code>
    /// </example>
    public static async ValueTask FlushOrThrowAsync(this PipeWriter writer, CancellationToken cancellationToken = default)
    {
        if ((await writer.FlushAsync(cancellationToken)).IsCompleted)
        {
            throw new ConnectionClosedException();
        }
    }

}
