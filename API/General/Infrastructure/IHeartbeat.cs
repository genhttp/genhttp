namespace GenHTTP.Api.Infrastructure;

/// <summary>
/// Regularly notifies its subscribers, so handlers with long-lived connections can keep
/// them alive without a timer of their own.
/// </summary>
/// <remarks>
/// Every subscriber is notified once per <see cref="Interval" />, but not all of them at the
/// same time, so the work of many connections is spread evenly.
/// </remarks>
public interface IHeartbeat
{

    /// <summary>
    /// The time between two notifications of the same subscriber. The first one may arrive earlier.
    /// </summary>
    TimeSpan Interval { get; }

    /// <summary>
    /// Registers a callback to be invoked on every beat.
    /// </summary>
    /// <param name="callback">Invoked on every beat, returning false (or throwing) ends the subscription</param>
    /// <returns>The subscription, to be disposed as soon as it is no longer needed</returns>
    /// <remarks>
    /// Callbacks are not awaited before others are invoked, so they may take their time but must not
    /// block the thread. One that takes longer than the interval is invoked again in the meantime, and
    /// one that is already running when the subscription is disposed runs to its end.
    /// </remarks>
    /// <example>
    /// <code>
    /// using var subscription = request.Server.Heartbeat?.Subscribe(async () =>
    /// {
    ///     await connection.PingAsync();
    ///     return true;
    /// });
    /// </code>
    /// </example>
    IDisposable Subscribe(Func<ValueTask<bool>> callback);

}
