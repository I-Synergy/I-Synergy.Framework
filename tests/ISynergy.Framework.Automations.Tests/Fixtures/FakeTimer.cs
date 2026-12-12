namespace ISynergy.Framework.Automations.Tests.Fixtures;

/// <summary>
/// A timer owned by <see cref="FakeTimeProvider"/>. It fires only when the fake clock advances.
/// </summary>
internal sealed class FakeTimer : ITimer
{
    private readonly FakeTimeProvider _owner;
    private readonly TimerCallback _callback;
    private readonly object? _state;
    private TimeSpan _period;

    internal FakeTimer(FakeTimeProvider owner, TimerCallback callback, object? state, DateTimeOffset dueTime, TimeSpan period)
    {
        _owner = owner;
        _callback = callback;
        _state = state;
        _period = period;
        DueTime = dueTime;
    }

    internal DateTimeOffset DueTime { get; private set; }

    internal bool IsScheduled { get; private set; } = true;

    internal void Fire(DateTimeOffset now)
    {
        if (_period == Timeout.InfiniteTimeSpan || _period == TimeSpan.Zero)
            IsScheduled = false;
        else
            DueTime = now + _period;

        _callback(_state);
    }

    /// <inheritdoc />
    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        _period = period;
        IsScheduled = dueTime != Timeout.InfiniteTimeSpan;
        DueTime = _owner.GetUtcNow() + dueTime;
        return true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        IsScheduled = false;
        _owner.Remove(this);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}
