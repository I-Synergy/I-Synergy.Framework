using ISynergy.Framework.AspNetCore.Notifications.Models;

namespace ISynergy.Framework.AspNetCore.Notifications.Abstractions;

/// <summary>
/// Tells who can receive notifications. Only the application knows its applications and users, so it implements this.
/// </summary>
public interface INotificationAudienceProvider
{
    /// <summary>Gets the applications, in the order an administrator sees them.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The applications.</returns>
    Task<IReadOnlyList<NotificationApplication>> GetApplicationsAsync(CancellationToken cancellationToken = default);

    /// <summary>Finds one user by exactly what an administrator typed, for example an e-mail address.</summary>
    /// <param name="search">The text.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The user, or <see langword="null"/> when there is none.</returns>
    Task<NotificationUser?> FindUserAsync(string search, CancellationToken cancellationToken = default);

    /// <summary>Gets users by their identifiers. Users that do not exist are left out.</summary>
    /// <param name="userIds">The identifiers.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The users.</returns>
    Task<IReadOnlyList<NotificationUser>> GetUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default);
}
