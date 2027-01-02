using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Options;
using Microsoft.Maui.Controls;

namespace ISynergy.Framework.Notifications.Maui.Services;

/// <summary>
/// Starts receiving notifications with the first window, and follows when the user leaves the application and returns.
/// </summary>
internal sealed class NotificationWindowObserver(INotificationService notifications, NotificationClientOptions options, TimeProvider clock)
{
    private readonly HashSet<Guid> _windows = [];
    private DateTimeOffset? _stoppedAt;

    /// <summary>Follows a window. A window that is already followed is left alone.</summary>
    /// <param name="window">The window.</param>
    public void Observe(Window window)
    {
        if (!_windows.Add(window.Id))
            return;

        window.Stopped += (_, _) => _stoppedAt = clock.GetUtcNow();
        window.Resumed += (_, _) => OnResumed();
        window.Destroying += (_, _) => _windows.Remove(window.Id);

        notifications.Start();
    }

    private void OnResumed()
    {
        if (_stoppedAt is not { } stoppedAt)
            return;

        _stoppedAt = null;

        if (clock.GetUtcNow() - stoppedAt >= options.ReopenedAfter)
            notifications.Reopened();
        else
            notifications.Refresh();
    }
}
