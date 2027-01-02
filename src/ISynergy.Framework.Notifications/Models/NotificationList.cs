namespace ISynergy.Framework.Notifications.Models;

/// <summary>
/// The open notifications for everyone and for one application. It is the same for every user and holds nothing personal.
/// </summary>
/// <param name="Messages">The notifications, oldest first.</param>
public sealed record NotificationList(IReadOnlyList<NotificationMessage> Messages);
