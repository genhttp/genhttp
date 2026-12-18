using System.Buffers;

using GenHTTP.Api.Protocol;
using GenHTTP.Modules.IO.Streaming;

namespace GenHTTP.Modules.Compression.Providers;

internal sealed class StreamCompressingSink : IResponseSink, IAsyncDisposable
{
    private readonly IResponseSink _target;

    private StreamBufferWriter? _writer;

    internal StreamCompressingSink(IResponseSink target, Stream compressingStream)
    {
        _target = target;
        Stream = compressingStream;
    }

    public IBufferWriter<byte> Writer => _writer ??= new StreamBufferWriter(Stream);

    public Stream Stream { get; }

    public ValueTask FlushAsync(CancellationToken cancellationToken = default) => _target.FlushAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        _writer?.Dispose();
        await Stream.DisposeAsync();
    }
}
