using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Models;

namespace ISynergy.Framework.Notifications.Client.Abstractions;

/// <summary>
/// Shows a notification to the user. MAUI and Blazor each have their own; an application can register another one.
/// </summary>
public interface INotificationPresenter
{
    /// <summary>
    /// Shows a notification and waits for the answer. Only one is shown at a time. It waits by itself until the
    /// application can show something, and it opens the page of the extra button.
    /// </summary>
    /// <param name="prompt">The notification.</param>
    /// <param name="cancellationToken">Cancelled when the application closes.</param>
    /// <returns>What the user did.</returns>
    Task<NotificationResults> ShowAsync(NotificationPrompt prompt, CancellationToken cancellationToken = default);
}
