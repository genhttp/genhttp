using GenHTTP.Api.Infrastructure;

using GenHTTP.Engine.Shared.Infrastructure;

namespace GenHTTP.Testing.Acceptance.Utilities;

/// <summary>
/// Lets all servers beat quickly until disposed, so tests do not have to wait
/// for the regular interval.
/// </summary>
internal sealed class FastHeartbeat : IHeartbeat, IDisposable
{
    private readonly IHeartbeat _regular = Heartbeat.Shared;

    private readonly Heartbeat _fast = new(TimeSpan.FromMilliseconds(450));

    private int _subscribers;

    public FastHeartbeat() => Heartbeat.Shared = this;

    public TimeSpan Interval => _fast.Interval;

    public IDisposable Subscribe(Func<ValueTask<bool>> callback)
    {
        Interlocked.Increment(ref _subscribers);

        return new Subscription(this, _fast.Subscribe(callback));
    }

    /// <summary>
    /// Waits until every handler has returned its subscription.
    /// </summary>
    public async Task WaitUntilUnusedAsync(CancellationToken token)
    {
        while (Volatile.Read(ref _subscribers) > 0)
        {
            await Task.Delay(10, token);
        }
    }

    public void Dispose() => Heartbeat.Shared = _regular;

    private sealed class Subscription(FastHeartbeat heartbeat, IDisposable subscription) : IDisposable
    {

        public void Dispose()
        {
            subscription.Dispose();
            Interlocked.Decrement(ref heartbeat._subscribers);
        }

    }

}
