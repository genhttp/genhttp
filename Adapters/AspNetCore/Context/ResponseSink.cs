using System.Buffers;
using System.IO.Pipelines;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Engine.Shared.Types;
using GenHTTP.Modules.IO.Streaming;

namespace GenHTTP.Adapters.AspNetCore.Context;

internal sealed class ResponseSink(IClientContext context) : IResponseSink
{
    private WritingStream? _stream;

    public IBufferWriter<byte> Writer => context.Writer;

    public Stream Stream => _stream ??= new WritingStream(context.Writer, context.Stream);

    public ValueTask FlushAsync(CancellationToken cancellationToken = default)
    {
        var writer = context.Writer;

        if (writer.CanGetUnflushedBytes && writer.UnflushedBytes > 0)
        {
            return writer.FlushOrThrowAsync(cancellationToken);
        }

        return FlushStreamAsync(writer, cancellationToken);
    }

    // A stream pipe writer that holds no bytes does not flush its stream,
    // so Kestrel would not send the response head before the first body byte.
    private async ValueTask FlushStreamAsync(PipeWriter writer, CancellationToken cancellationToken)
    {
        await writer.FlushOrThrowAsync(cancellationToken);

        await context.Stream.FlushAsync(cancellationToken);
    }

    public void Apply() => _stream = null;

}
