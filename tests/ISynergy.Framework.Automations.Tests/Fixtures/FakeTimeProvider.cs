namespace ISynergy.Framework.Automations.Tests.Fixtures;

/// <summary>
/// A time provider whose clock only moves when a test calls <see cref="Advance"/>.
/// Timers fire synchronously inside <see cref="Advance"/>, so timer tests never wait in real time.
/// </summary>
internal sealed class FakeTimeProvider : TimeProvider
{
    private readonly List<FakeTimer> _timers = [];
    private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => _now;

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new FakeTimer(this, callback, state, _now + dueTime, period);

        lock (_timers)
            _timers.Add(timer);

        return timer;
    }

    /// <summary>
    /// Moves the clock forward and fires every timer that becomes due, in due-time order.
    /// Timers created while firing and already due are fired too.
    /// </summary>
    /// <param name="delta">How far to move the clock.</param>
    public void Advance(TimeSpan delta)
    {
        var target = _now + delta;

        while (NextDue(target) is { } timer)
        {
            if (timer.DueTime > _now)
                _now = timer.DueTime;

            timer.Fire(_now);
        }

        _now = target;
    }

    internal void Remove(FakeTimer timer)
    {
        lock (_timers)
            _timers.Remove(timer);
    }

    private FakeTimer? NextDue(DateTimeOffset target)
    {
        lock (_timers)
        {
            return _timers
                .Where(t => t.IsScheduled && t.DueTime <= target)
                .OrderBy(t => t.DueTime)
                .FirstOrDefault();
        }
    }
}
