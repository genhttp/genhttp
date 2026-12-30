using GenHTTP.Api.Protocol;

namespace GenHTTP.Modules.ServerSentEvents;

/// <summary>
/// A connection to a client that listens for server-sent events.
/// </summary>
/// <remarks>
/// Messages are sent immediately and as a whole, so events can be sent from several threads at once.
/// </remarks>
public interface IEventConnection
{

    /// <summary>
    /// The request that initially caused the event stream.
    /// </summary>
    IRequest Request { get; }

    /// <summary>
    /// The ID of the last event the client received before it lost its previous connection,
    /// or null, if there was none.
    /// </summary>
    /// <remarks>
    /// Allows to resume the stream where the client left off. Sent by the client, so
    /// it may contain any value.
    /// </remarks>
    string? LastEventId { get; }

    /// <summary>
    /// Whether events can still be sent. False as soon as the client is found to be gone or
    /// has been told to reconnect.
    /// </summary>
    bool Connected { get; }

    /// <summary>
    /// Cancelled as soon as no more events can be sent, either because the client is gone, because it has
    /// been told to reconnect or because the generator has completed.
    /// </summary>
    /// <remarks>
    /// Pass this token when waiting for the next event, so the generator does not
    /// wait on behalf of a client that is gone.
    /// </remarks>
    CancellationToken Aborted => CancellationToken.None;

    /// <summary>
    /// Sends a comment, which is ignored by the client.
    /// </summary>
    /// <param name="comment">The comment to be sent (a single line)</param>
    /// <returns>true, if the comment has been sent, false if the client is no longer connected</returns>
    ValueTask<bool> CommentAsync(string comment);

    /// <summary>
    /// Sends an event with the given data.
    /// </summary>
    /// <param name="data">The data to be sent (a single line)</param>
    /// <param name="eventType">The type of the event, which allows the client to listen for specific events only</param>
    /// <param name="eventId">The ID of the event, provided as <see cref="LastEventId" /> if the client reconnects</param>
    /// <returns>true, if the event has been sent, false if the client is no longer connected</returns>
    ValueTask<bool> DataAsync(string data, string? eventType = null, string? eventId = null);

    /// <summary>
    /// Sends an event with the given value, using the formatters of the event source for the
    /// types they support (such as numbers or dates) and JSON for any other type.
    /// </summary>
    /// <param name="data">The value to be sent</param>
    /// <param name="eventType">The type of the event, which allows the client to listen for specific events only</param>
    /// <param name="eventId">The ID of the event, provided as <see cref="LastEventId" /> if the client reconnects</param>
    /// <typeparam name="T">The type of the value to be sent</typeparam>
    /// <returns>true, if the event has been sent, false if the client is no longer connected</returns>
    ValueTask<bool> DataAsync<T>(T data, string? eventType = null, string? eventId = null);

    /// <summary>
    /// Tells the client to reconnect after the given time. No more events can be sent
    /// afterward, so the generator should complete.
    /// </summary>
    /// <param name="milliseconds">The time the client should wait before it reconnects</param>
    /// <returns>true, if the client has been told to reconnect, false if it is no longer connected</returns>
    ValueTask<bool> RetryAsync(int milliseconds);

}
