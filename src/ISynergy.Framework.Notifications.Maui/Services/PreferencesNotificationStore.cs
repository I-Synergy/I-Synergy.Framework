using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Options;
using Microsoft.Maui.Storage;

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// Remembers what the user did in the preferences of the application.
/// </summary>
internal sealed class PreferencesNotificationStore(IPreferences preferences, NotificationClientOptions options) : INotificationStore
{
    private readonly string _prefix = $"isynergy.notifications.{options.Application}.";

    /// <inheritdoc />
    public ValueTask<string?> ReadAsync(string key, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(preferences.Get<string?>(_prefix + key, null));

    /// <inheritdoc />
    public ValueTask WriteAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        preferences.Set(_prefix + key, value);
        return ValueTask.CompletedTask;
    }
}
