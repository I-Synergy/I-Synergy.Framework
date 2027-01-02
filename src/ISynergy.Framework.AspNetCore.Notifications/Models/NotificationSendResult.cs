using ISynergy.Framework.AspNetCore.Notifications.Enumerations;

namespace ISynergy.Framework.AspNetCore.Notifications.Models;

/// <summary>
/// The result of sending a notification.
/// </summary>
/// <param name="NotificationId">The identifier, or <see langword="null"/> when nothing was sent.</param>
/// <param name="Errors">What has to be corrected first.</param>
public sealed record NotificationSendResult(Guid? NotificationId, IReadOnlyList<NotificationErrors> Errors);
