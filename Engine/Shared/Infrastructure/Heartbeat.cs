using GenHTTP.Api.Infrastructure;

namespace GenHTTP.Engine.Shared.Infrastructure;

/// <summary>
/// Spreads its subscribers over a number of slots and notifies one slot per tick.
/// </summary>
public sealed class Heartbeat : IHeartbeat
{
    private const int SlotCount = 9;

    private readonly HashSet<Subscription>[] _slots = [.. Enumerable.Range(0, SlotCount).Select(_ => new HashSet<Subscription>())];

    private readonly Lock _lock = new();

    private readonly Timer _timer;

    private readonly TimeSpan _tick;

    private int _subscribers, _nextSlot, _currentSlot;

    #region Get-/Setters

    /// <summary>
    /// The heartbeat used by all servers within this process. Beats often enough to
    /// stay below the idle timeout of 60 seconds commonly used by reverse proxies.
    /// </summary>
    public static IHeartbeat Shared { get; internal set; } = new Heartbeat(TimeSpan.FromSeconds(45));

    public TimeSpan Interval { get; }

    #endregion

    #region Initialization

    internal Heartbeat(TimeSpan interval)
    {
        Interval = interval;

        _tick = interval / SlotCount;

        // the timer must not capture the context of the request that happens to need it first
        using var _ = ExecutionContext.SuppressFlow();

        _timer = new Timer(_ => Beat(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    #endregion

    #region Functionality

    public IDisposable Subscribe(Func<ValueTask<bool>> callback)
    {
        lock (_lock)
        {
            var slot = _slots[_nextSlot];

            _nextSlot = (_nextSlot + 1) % SlotCount;

            var subscription = new Subscription(this, slot, callback);

            slot.Add(subscription);

            if (_subscribers++ == 0)
            {
                _timer.Change(_tick, _tick);
            }

            return subscription;
        }
    }

    private void Unsubscribe(Subscription subscription)
    {
        lock (_lock)
        {
            if (subscription.Slot.Remove(subscription) && --_subscribers == 0)
            {
                _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void Beat()
    {
        Subscription[] due;

        lock (_lock)
        {
            due = [.. _slots[_currentSlot]];

            _currentSlot = (_currentSlot + 1) % SlotCount;
        }

        foreach (var subscription in due)
        {
            _ = subscription.BeatAsync();
        }
    }

    #endregion

    #region Subscription

    private sealed class Subscription(Heartbeat heartbeat, HashSet<Subscription> slot, Func<ValueTask<bool>> callback) : IDisposable
    {

        internal HashSet<Subscription> Slot => slot;

        internal async Task BeatAsync()
        {
            var active = false;

            try
            {
                active = await callback();
            }
            finally
            {
                if (!active)
                {
                    Dispose();
                }
            }
        }

        public void Dispose() => heartbeat.Unsubscribe(this);

    }

    #endregion

}
