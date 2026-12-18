namespace GenHTTP.Modules.IO.Ranges;

/// <summary>
/// A stream that can be configured to just write a specified
/// portion of the incoming data into the underlying stream.
/// </summary>
public sealed class RangedStream : Stream
{

    #region Initialization

    /// <summary>
    /// Creates a ranged stream that writes the specified portion of
    /// data to the given target stream.
    /// </summary>
    /// <param name="target">The stream to write to</param>
    /// <param name="start">The zero based index of the starting position</param>
    /// <param name="end">The zero based index of the inclusive end position</param>
    public RangedStream(Stream target, ulong start, ulong end)
    {
        Target = target;

        Start = (long)start;
        End = (long)end;
    }

    #endregion

    #region Get-/Setters

    private Stream Target { get; }

    private long Start { get; }

    private long End { get; }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => End - Start;

    public override long Position { get; set; }

    internal long Written { get; private set; }

    #endregion

    #region Functionality

    public override void Flush() => Target.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken) => Target.FlushAsync(cancellationToken);

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        var (offset, count) = Select(buffer.Length);

        if (count > 0)
        {
            Target.Write(buffer.Slice(offset, count));
        }
    }

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var (offset, count) = Select(buffer.Length);

        return count > 0 ? Target.WriteAsync(buffer.Slice(offset, count), cancellationToken) : ValueTask.CompletedTask;
    }

    private (int Offset, int Count) Select(int count)
    {
        var position = Position;

        Position += count;

        if (position > End || (position + count) <= Start)
        {
            return (0, 0);
        }

        var writeStart = Math.Max(position, Start);
        var writeEnd = Math.Min(position + count - 1, End);

        var actualCount = writeEnd - writeStart + 1;

        Written += actualCount;

        return ((int)(writeStart - position), (int)actualCount);
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    #endregion

}
