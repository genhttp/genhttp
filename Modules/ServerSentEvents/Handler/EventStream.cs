using System.Text.Json;

using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Conversion.Formatters;

using Microsoft.Extensions.Logging;

namespace GenHTTP.Modules.ServerSentEvents.Handler;

public sealed class EventStream : IResponseContent
{
    private const int ErrorRetryTimeout = 30_000;

    #region Get-/Setters

    public ulong? Length => null;

    public ContentType? Type => ContentType.TextEventStream;

    public ReadOnlyMemory<byte>? Encoding => null;

    private IRequest Request { get; }

    private string? LastEventId { get; }

    private Func<IEventConnection, ValueTask> Generator { get; }

    private FormatterRegistry Formatters { get; }

    /// <summary>
    /// Whether the connection is kept alive by sending empty comments if idle.
    /// </summary>
    public bool KeepAlive { get; init; } = true;

    /// <summary>
    /// The options used to serialize data to JSON or null, if the default should be used.
    /// </summary>
    public JsonSerializerOptions? Serialization { get; init; }

    #endregion

    #region Initialization

    public EventStream(IRequest request, string? lastEventId, Func<IEventConnection, ValueTask> generator, FormatterRegistry formatters)
    {
        Request = request;
        LastEventId = lastEventId;
        Generator = generator;
        Formatters = formatters;
    }

    #endregion

    public ValueTask<ulong?> CalculateChecksumAsync() => new();

    public async ValueTask WriteAsync(Stream target, uint bufferSize)
    {
        await using var connection = new EventConnection(Request, LastEventId, target, Formatters) { Serialization = Serialization };

        if (KeepAlive)
        {
            connection.KeepAlive();
        }

        try
        {
            await Generator(connection);
        }
        catch (OperationCanceledException) when (connection.Aborted.IsCancellationRequested)
        {
            // the client is gone, and the generator noticed
        }
        catch (Exception e)
        {
            var logger = Request.Server.Logging.CreateLogger(GetType());

            logger.LogError(e, "Unhandled exception in event stream generator");

            await connection.RetryAsync(ErrorRetryTimeout);
        }
    }

    public async ValueTask WriteAsync(IResponseSink sink)
    {
        await sink.FlushAsync();

        await WriteAsync(sink.Stream, 0);
    }

}
