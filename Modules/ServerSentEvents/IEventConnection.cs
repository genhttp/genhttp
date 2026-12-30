using GenHTTP.Api.Protocol;

namespace GenHTTP.Modules.ServerSentEvents;

public interface IEventConnection
{

    IRequest Request { get; }

    string? LastEventId { get; }

    bool Connected { get; }

    /// <summary>
    /// Cancelled as soon as the connection has ended, either because the client is gone
    /// or because the generator has completed.
    /// </summary>
    /// <remarks>
    /// Pass this token when waiting for the next event, so the generator does not
    /// wait on behalf of a client that is gone.
    /// </remarks>
    CancellationToken Aborted => CancellationToken.None;

    ValueTask<bool> CommentAsync(string comment);

    ValueTask<bool> DataAsync(string data, string? eventType = null, string? eventId = null);

    ValueTask<bool> DataAsync<T>(T data, string? eventType = null, string? eventId = null);

    ValueTask<bool> RetryAsync(int milliseconds);

}
