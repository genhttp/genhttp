using System.Buffers;
using System.IO.Pipelines;
using System.Runtime.CompilerServices;

using GenHTTP.Api.Infrastructure;

namespace GenHTTP.Engine.Boring.Protocol.Sinks;

/// <summary>A write-only stream over a pipe, for content that only knows how to write to a Stream.</summary>
// Not Shared's WritingStream: its Flush blocks a pool thread on FlushAsync.
internal sealed class Http1WriterStream(IBufferWriter<byte> sink, PipeWriter flush) : Stream
{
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
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // Already synchronous: the write is a copy, so there is nothing to await.
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        Write(buffer.AsSpan(offset, count));
        return Task.CompletedTask;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // The memory overload, likewise finishing before it returns.
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        Write(buffer.Span);
        return ValueTask.CompletedTask;
    }

    // No-op on purpose: a sync flush would block a pool thread on the network. The bytes drain at the
    // end-of-response FlushAsync.
    public override void Flush() { }

    // The real flush: pushes what is buffered out to the connection. Boring reports a peer that
    // went away as a completed flush, never as an exception. A Stream has no other way to say so
    // than to throw - so a writer that loops until a write fails (a server-sent event source, a
    // long download) stops instead of producing for nobody forever.
    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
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
