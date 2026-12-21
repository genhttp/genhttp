using System.Buffers;

namespace GenHTTP.Api.Protocol;

/// <summary>
/// Exposes channels that can be used by response content
/// instances to write data to the response body.
/// </summary>
public interface IResponseSink
{

    /// <summary>
    /// A writer which can be used to write the response body.
    /// </summary>
    IBufferWriter<byte> Writer { get; }

    /// <summary>
    /// A write-only stream which can be used to write the response body.
    /// </summary>
    Stream Stream { get; }

    /// <summary>
    /// Sends the data written so far to the client.
    /// </summary>
    /// <param name="cancellationToken">Cancels waiting for the client to accept the data</param>
    /// <remarks>
    /// Content writing a large body should flush after every chunk, so the body
    /// is not held in memory and a slow client slows down the writer. Small bodies
    /// do not need to be flushed, as they are sent together with the response headers.
    /// </remarks>
    /// <exception cref="IOException">Thrown if the client closed the connection (e.g. a <see cref="Infrastructure.ConnectionClosedException"/>)</exception>
    ValueTask FlushAsync(CancellationToken cancellationToken = default);

}
