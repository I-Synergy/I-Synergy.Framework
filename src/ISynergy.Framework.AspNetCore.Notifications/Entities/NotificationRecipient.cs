namespace ISynergy.Framework.AspNetCore.Notifications.Entities;

/// <summary>
/// A signed-in user and a notification. It is the only place where a user is stored, so deleting the rows of a user
/// removes everything that is known about them here.
/// </summary>
public class NotificationRecipient
{
    /// <summary>Gets or sets the notification.</summary>
    public Guid NotificationId { get; set; }

    /// <summary>Gets or sets the user.</summary>
    public Guid UserId { get; set; }

    /// <summary>Gets or sets when the user confirmed it; <see langword="null"/> while that has not happened.</summary>
    public DateTimeOffset? ConfirmedAt { get; set; }

    /// <summary>Gets or sets the notification.</summary>
    public Notification Notification { get; set; } = null!;
}
