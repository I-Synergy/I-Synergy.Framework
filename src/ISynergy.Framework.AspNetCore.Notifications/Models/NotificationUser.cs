namespace ISynergy.Framework.AspNetCore.Notifications.Models;

/// <summary>
/// A user who can receive a notification.
/// </summary>
/// <param name="UserId">The identifier, as it is in the access token.</param>
/// <param name="Name">The name or address an administrator knows the user by.</param>
public sealed record NotificationUser(Guid UserId, string Name);
