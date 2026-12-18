using System.Buffers;
using System.IO.Pipelines;
using System.Runtime.CompilerServices;

using GenHTTP.Api.Infrastructure;

namespace GenHTTP.Engine.Ioxide.Protocol.Sinks;

/// <summary>A write-only stream over a pipe, for content that only knows how to write to a Stream.</summary>
// Not Shared's WritingStream: its Flush blocks on FlushAsync, and on a reactor thread that
// waits for a pipe only that same thread completes.
internal sealed class Http1WriterStream(IBufferWriter<byte> sink, PipeWriter flush) : Stream
{
    // What WriteAsync lets pile up before it flushes: ioxide's default write slab.
    private const int FlushThreshold = 16 * 1024;

    private long _unflushed;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // Copies straight into the pipe's own buffer, so nothing is staged in between.
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        var destination = sink.GetSpan(buffer.Length);
        buffer.CopyTo(destination);
        sink.Advance(buffer.Length);
        _unflushed += buffer.Length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // The array overload, over the span one.
    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // One byte, without going through a span the caller has to allocate.
    public override void WriteByte(byte value)
    {
        var span = sink.GetSpan(1);
        span[0] = value;
        sink.Advance(1);
        _unflushed++;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // The array overload, over the memory one.
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // Copies as Write does, and flushes once enough has piled up, so a body written this way is streamed.
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        Write(buffer.Span);
        return _unflushed < FlushThreshold ? ValueTask.CompletedTask : new(FlushAsync(cancellationToken));
    }

    // No-op on purpose: a sync flush would block the reactor thread on a pipe only that
    // reactor completes. The bytes drain at the end-of-response FlushAsync.
    public override void Flush() { }

    // The real flush: pushes what is buffered out to the connection. ioxide reports a peer that
    // went away as a completed flush, never as an exception. A Stream has no other way to say so
    // than to throw - so a writer that loops until a write fails (a server-sent event source, a
    // long download) stops instead of producing for nobody forever.
    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        _unflushed = 0;

        if ((await flush.FlushAsync(cancellationToken)).IsCompleted)
        {
            throw new ConnectionClosedException();
        }
    }

    // Write-only, so reading is a mistake worth reporting.
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    // A response body only goes forwards.
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    // The length is whatever gets written, and it cannot be declared in advance.
    public override void SetLength(long value) => throw new NotSupportedException();
}
