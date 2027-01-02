using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Options;
using Microsoft.Maui.Storage;

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// Remembers what the user did in the preferences of the application.
/// </summary>
internal sealed class PreferencesNotificationStore(IPreferences preferences, NotificationClientOptions options) : INotificationStore
{
    private readonly string _key = $"isynergy.notifications.{options.Application}";

    /// <inheritdoc />
    public ValueTask<string?> ReadAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(preferences.Get<string?>(_key, null));

    /// <inheritdoc />
    public ValueTask WriteAsync(string value, CancellationToken cancellationToken = default)
    {
        preferences.Set(_key, value);
        return ValueTask.CompletedTask;
    }
}
