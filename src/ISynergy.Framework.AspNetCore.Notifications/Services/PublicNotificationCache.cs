using ISynergy.Framework.AspNetCore.Notifications.Entities;

namespace ISynergy.Framework.AspNetCore.Notifications.Services;

/// <summary>
/// Keeps the open notifications for everyone and for applications in memory, because every open application asks for them
/// at the same moment. It holds them for a minute, so that another instance of the server follows within that time.
/// </summary>
internal sealed class PublicNotificationCache(TimeProvider clock) : IDisposable
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private Entry? _entry;
    private int _generation;

    /// <summary>Gets the notifications, and reads them with <paramref name="load"/> when they are not in memory.</summary>
    public async Task<IReadOnlyList<Notification>> GetAsync(
        Func<CancellationToken, Task<IReadOnlyList<Notification>>> load,
        CancellationToken cancellationToken)
    {
        if (GetCurrent() is { } current)
            return current;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (GetCurrent() is { } loaded)
                return loaded;

            // A change during the read makes what was read outdated, so the generation is taken before it.
            var generation = Volatile.Read(ref _generation);
            var notifications = await load(cancellationToken).ConfigureAwait(false);
            Volatile.Write(ref _entry, new Entry(notifications, generation, clock.GetUtcNow() + Lifetime));

            return notifications;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Forgets the notifications, after a change.</summary>
    public void Invalidate() => Interlocked.Increment(ref _generation);

    /// <inheritdoc />
    public void Dispose() => _gate.Dispose();

    private IReadOnlyList<Notification>? GetCurrent() =>
        Volatile.Read(ref _entry) is { } entry && entry.Generation == Volatile.Read(ref _generation) && entry.ExpiresAt > clock.GetUtcNow()
            ? entry.Notifications
            : null;

    private sealed record Entry(IReadOnlyList<Notification> Notifications, int Generation, DateTimeOffset ExpiresAt);
}
