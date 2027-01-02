using ISynergy.Framework.Notifications.Enumerations;

namespace ISynergy.Framework.AspNetCore.Notifications.Entities;

/// <summary>
/// A notification as it is stored.
/// </summary>
public class Notification
{
    /// <summary>Gets or sets the identifier.</summary>
    public Guid NotificationId { get; set; }

    /// <summary>Gets or sets who receives it.</summary>
    public NotificationAudiences Audience { get; set; }

    /// <summary>
    /// Gets or sets the code of the application. Required for <see cref="NotificationAudiences.Application"/>; for one
    /// user it narrows the notification to that application.
    /// </summary>
    public string? Application { get; set; }

    /// <summary>Gets or sets the platforms it is meant for.</summary>
    public NotificationPlatforms Platforms { get; set; }

    /// <summary>Gets or sets the version from which it no longer applies.</summary>
    public string? OlderThanVersion { get; set; }

    /// <summary>Gets or sets the extra button.</summary>
    public NotificationActions Action { get; set; }

    /// <summary>Gets or sets the page the extra button opens.</summary>
    public string? ActionUrl { get; set; }

    /// <summary>Gets or sets when it was written.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets from when it is shown.</summary>
    public DateTimeOffset StartsAt { get; set; }

    /// <summary>Gets or sets until when it is shown.</summary>
    public DateTimeOffset? EndsAt { get; set; }

    /// <summary>Gets or sets when it was withdrawn.</summary>
    public DateTimeOffset? WithdrawnAt { get; set; }

    /// <summary>
    /// Gets or sets how often it was confirmed by somebody who is not signed in. It is approximate: nothing about these
    /// people is stored, so one person on two devices counts twice.
    /// </summary>
    public int AnonymousConfirmations { get; set; }

    /// <summary>
    /// Gets or sets when sending to closed applications began; <see langword="null"/> while that has not happened. The
    /// server that sets it sends, so several servers never send the same notification twice.
    /// </summary>
    public DateTimeOffset? PushedAt { get; set; }

    /// <summary>Gets or sets how many devices a push service accepted it for.</summary>
    public int PushedDevices { get; set; }

    /// <summary>Gets the texts.</summary>
    public ICollection<NotificationTranslation> Translations { get; } = [];

    /// <summary>Gets the receiver of a notification for one user, and the signed-in users who confirmed one for more people.</summary>
    public ICollection<NotificationRecipient> Recipients { get; } = [];
}
