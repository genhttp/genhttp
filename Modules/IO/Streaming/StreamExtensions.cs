using System.Buffers;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

namespace GenHTTP.Modules.IO.Streaming;

public static class StreamExtensions
{
    private static readonly ArrayPool<byte> Pool = ArrayPool<byte>.Shared;

    public static async ValueTask CopyPooledAsync(this Stream source, Stream target, uint bufferSize)
    {
        if (source.CanSeek && source.Position != 0)
        {
            source.Seek(0, SeekOrigin.Begin);
        }

        var buffer = Pool.Rent((int)bufferSize);

        var memory = buffer.AsMemory();

        try
        {
            int read;

            do
            {
                read = await source.ReadAsync(memory);

                if (read > 0)
                {
                    await target.WriteAsync(memory[..read]);
                }
            }
            while (read > 0);
        }
        finally
        {
            Pool.Return(buffer);
        }
    }

    /// <summary>
    /// Efficiently calculates the checksum of the stream, beginning
    /// from the current position. Resets the position to the previous
    /// one.
    /// </summary>
    /// <returns>The checksum of the stream</returns>
    public static async ValueTask<ulong?> CalculateChecksumAsync(this Stream stream)
    {
        if (stream.CanSeek)
        {
            var position = stream.Position;

            try
            {
                unchecked
                {
                    ulong hash = 17;

                    var buffer = Pool.Rent(4096);

                    try
                    {
                        int read;

                        do
                        {
                            read = await stream.ReadAsync(buffer);

                            for (var i = 0; i < read; i++)
                            {
                                hash = hash * 23 + buffer[i];
                            }
                        }
                        while (read > 0);
                    }
                    finally
                    {
                        Pool.Return(buffer);
                    }

                    return hash;
                }
            }
            finally
            {
                stream.Seek(position, SeekOrigin.Begin);
            }
        }

        return null;
    }

    /// <summary>
    /// Copies the stream from its current position to the given sink,
    /// flushing once about one write buffer (<see cref="BufferSize.Write"/>)
    /// has been written so that a large body is not held in memory, and whenever the stream has no
    /// more data ready so that a slow source is sent as it is read.
    /// </summary>
    /// <param name="stream">The stream to be copied</param>
    /// <param name="target">The sink to write the stream to</param>
    /// <param name="cancellationToken">Cancels reading and flushing</param>
    /// <remarks>
    /// A seekable stream is not flushed after its last chunk, so a small
    /// body is sent together with the response headers.
    /// </remarks>
    public static async ValueTask WriteAsync(this Stream stream, IResponseSink target, CancellationToken cancellationToken = default)
    {
        var writer = target.Writer;

        var unflushed = 0;

        while (true)
        {
            var memory = writer.GetMemory();

            var read = await stream.ReadAsync(memory, cancellationToken);

            if (read == 0)
            {
                return;
            }

            writer.Advance(read);

            if (stream.CanSeek && stream.Position >= stream.Length)
            {
                return;
            }

            unflushed += read;

            if (unflushed >= ResponseSinkExtensions.FlushThreshold || read < memory.Length)
            {
                await target.FlushAsync(cancellationToken);

                unflushed = 0;
            }
        }
    }

    public static async ValueTask WriteAsync(this Stream stream, IBufferWriter<byte> target, CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var memory = target.GetMemory(64 * 1024);

            var read = await stream.ReadAsync(memory, cancellationToken).ConfigureAwait(false);

            if (read == 0)
            {
                break;
            }

            target.Advance(read);
        }
    }
    
}
