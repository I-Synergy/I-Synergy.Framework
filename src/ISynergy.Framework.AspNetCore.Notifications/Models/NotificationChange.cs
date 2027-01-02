using ISynergy.Framework.Notifications.Enumerations;

namespace ISynergy.Framework.AspNetCore.Notifications.Models;

/// <summary>
/// What an administrator did, for the audit trail of the application.
/// </summary>
/// <param name="NotificationId">The notification.</param>
/// <param name="IsWithdrawal">Whether it was withdrawn; otherwise it was sent.</param>
/// <param name="Audience">Who receives it.</param>
/// <param name="Application">The code of the application, if it is meant for one.</param>
/// <param name="UserId">The user, when it was sent to one user.</param>
/// <param name="Administrator">Who did it.</param>
public sealed record NotificationChange(
    Guid NotificationId,
    bool IsWithdrawal,
    NotificationAudiences Audience,
    string? Application,
    Guid? UserId,
    NotificationAdministrator Administrator);
