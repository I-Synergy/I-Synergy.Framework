namespace ISynergy.Framework.Notifications.Models;

/// <summary>
/// What only the signed-in user may know.
/// </summary>
/// <param name="Messages">The open notifications for this user that the user has not confirmed, oldest first.</param>
/// <param name="Confirmed">The open notifications for everyone or the application that the user confirmed, on any device.</param>
public sealed record PersonalNotificationList(IReadOnlyList<NotificationMessage> Messages, IReadOnlyList<Guid> Confirmed);
