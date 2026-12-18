using System.Buffers;

using GenHTTP.Api.Protocol;
using GenHTTP.Modules.IO.Streaming;

namespace GenHTTP.Modules.IO.Ranges;

public sealed class RangedSink(RangedStream stream) : IResponseSink, IDisposable
{
    private readonly IResponseSink? _target;

    private StreamBufferWriter? _writer;

    private long _flushed;

    internal RangedSink(IResponseSink target, ulong start, ulong end) : this(new RangedStream(target.Stream, start, end))
    {
        _target = target;
    }

    public IBufferWriter<byte> Writer => _writer ??= new StreamBufferWriter(Stream);

    public Stream Stream => stream;

    public ValueTask FlushAsync(CancellationToken cancellationToken = default)
    {
        if (stream.Written == _flushed)
        {
            return ValueTask.CompletedTask;
        }

        _flushed = stream.Written;

        return _target?.FlushAsync(cancellationToken) ?? new(stream.FlushAsync(cancellationToken));
    }

    public void Dispose() => _writer?.Dispose();

}
