using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using System.Linq.Expressions;

namespace ISynergy.Framework.AspNetCore.Notifications.Extensions;

/// <summary>
/// Turns a stored notification into what others see.
/// </summary>
internal static class NotificationExtensions
{
    /// <summary>The notifications that are shown now or will be.</summary>
    public static Expression<Func<Notification, bool>> IsNotOver(DateTimeOffset now) =>
        notification => notification.WithdrawnAt == null && (notification.EndsAt == null || notification.EndsAt > now);

    /// <summary>Maps the notification to the contract of the applications.</summary>
    public static NotificationMessage ToMessage(this Notification notification) => new()
    {
        Id = notification.NotificationId,
        Audience = notification.Audience,
        Texts = notification.Translations.ToDictionary(
            translation => translation.Language,
            translation => new NotificationText(translation.Title, translation.Body)),
        Platforms = notification.Platforms,
        OlderThanVersion = notification.OlderThanVersion,
        Action = notification.Action,
        ActionUrl = notification.ActionUrl,
        StartsAt = notification.StartsAt,
        EndsAt = notification.EndsAt
    };

    /// <summary>Gets the state at a moment.</summary>
    public static NotificationStatus GetStatus(this Notification notification, DateTimeOffset now)
    {
        if (notification.WithdrawnAt is not null)
            return NotificationStatus.Withdrawn;

        if (notification.EndsAt <= now)
            return NotificationStatus.Ended;

        return notification.StartsAt > now ? NotificationStatus.Scheduled : NotificationStatus.Active;
    }
}
