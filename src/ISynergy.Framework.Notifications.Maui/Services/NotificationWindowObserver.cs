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
    private Guid? _active;

    /// <summary>Gets a value indicating whether the user works in one of the windows now.</summary>
    public bool IsActive => _active is not null;

    /// <summary>Follows a window. A window that is already followed is left alone.</summary>
    /// <param name="window">The window.</param>
    public void Observe(Window window)
    {
        if (!_windows.Add(window.Id))
            return;

        window.Stopped += (_, _) => _stoppedAt = clock.GetUtcNow();
        window.Resumed += (_, _) => OnResumed();
        window.Activated += (_, _) => _active = window.Id;
        window.Deactivated += (_, _) => OnInactive(window);
        window.Destroying += (_, _) =>
        {
            _windows.Remove(window.Id);
            OnInactive(window);
        };

        notifications.Start();
    }

    private void OnInactive(Window window)
    {
        // Another window can have become active first.
        if (_active == window.Id)
            _active = null;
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
