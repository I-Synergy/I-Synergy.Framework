using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Models;
using ISynergy.Framework.Notifications.Client.Serialization;
using System.Text.Json;

namespace ISynergy.Framework.Notifications.Client.Services;

/// <summary>
/// What this device remembers about the open notifications. It is read before every use, because another tab of a web
/// application shares it.
/// </summary>
internal sealed class NotificationDeviceStates(INotificationStore store, TimeProvider clock)
{
    /// <summary>The name of the stored text.</summary>
    internal const string StoreKey = "answers";

    /// <summary>Long enough to outlive every list that misses a notification by accident, for example without a network.</summary>
    private static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(180);

    private static readonly NotificationDeviceState Unknown = new(false, false, null);

    private Dictionary<Guid, NotificationDeviceState> _states = [];

    /// <summary>Gets what is remembered about a notification.</summary>
    public NotificationDeviceState this[Guid notificationId] => _states.GetValueOrDefault(notificationId, Unknown);

    /// <summary>Gets the notifications that were confirmed here while the server could not be told.</summary>
    public IReadOnlyList<Guid> GetUnreported() => [.. _states.Where(state => state.Value is { Confirmed: true, Reported: false }).Select(state => state.Key)];

    /// <summary>Reads the store. A damaged text counts as nothing stored.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var json = await store.ReadAsync(StoreKey, cancellationToken).ConfigureAwait(false);

        try
        {
            _states = string.IsNullOrEmpty(json)
                ? []
                : JsonSerializer.Deserialize(json, NotificationStateJsonContext.Default.DictionaryGuidNotificationDeviceState) ?? [];
        }
        catch (JsonException)
        {
            _states = [];
        }
    }

    /// <summary>Remembers something about one notification.</summary>
    public async Task SetAsync(Guid notificationId, NotificationDeviceState state, CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken).ConfigureAwait(false);
        _states[notificationId] = state with { AnsweredAt = clock.GetUtcNow() };
        await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Ends every reminder, so that the notifications show again.</summary>
    public async Task WakeAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken).ConfigureAwait(false);

        var snoozed = _states.Where(state => state.Value.SnoozedUntil is not null).Select(state => state.Key).ToList();
        if (snoozed.Count == 0)
            return;

        foreach (var notificationId in snoozed)
            _states[notificationId] = _states[notificationId] with { SnoozedUntil = null };

        await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Forgets notifications that are no longer open and were answered long ago.</summary>
    public async Task ForgetAllExceptAsync(IReadOnlySet<Guid> open, CancellationToken cancellationToken)
    {
        var limit = clock.GetUtcNow() - RetentionPeriod;
        var gone = _states
            .Where(state => !open.Contains(state.Key) && state.Value.AnsweredAt < limit)
            .Select(state => state.Key)
            .ToList();

        if (gone.Count == 0)
            return;

        foreach (var notificationId in gone)
            _states.Remove(notificationId);

        await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private ValueTask SaveAsync(CancellationToken cancellationToken) =>
        store.WriteAsync(StoreKey, JsonSerializer.Serialize(_states, NotificationStateJsonContext.Default.DictionaryGuidNotificationDeviceState), cancellationToken);
}
