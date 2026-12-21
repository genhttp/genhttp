using System.Buffers;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;
using GenHTTP.Modules.IO.Streaming;

namespace GenHTTP.Engine.Shared.Types.Sinks;

internal sealed class RegularSink(IClientContext context) : IResponseSink
{
    private WritingStream? _stream;

    public IBufferWriter<byte> Writer => context.Writer;

    public Stream Stream => _stream ??= new WritingStream(context.Writer, context.Stream);

    public ValueTask FlushAsync(CancellationToken cancellationToken = default)
        => context.Writer.FlushOrThrowAsync(cancellationToken);

    public void Apply()
    {
        _stream = null;
    }

}
