namespace ISynergy.Framework.AspNetCore.Notifications.Models;

/// <summary>
/// A signed-in user and whether the user confirmed a notification.
/// </summary>
/// <param name="UserId">The user.</param>
/// <param name="Name">The name, or <see langword="null"/> when the user is not known any more.</param>
/// <param name="ConfirmedAt">When the user confirmed it; <see langword="null"/> when that has not happened.</param>
public sealed record NotificationConfirmation(Guid UserId, string? Name, DateTimeOffset? ConfirmedAt);
