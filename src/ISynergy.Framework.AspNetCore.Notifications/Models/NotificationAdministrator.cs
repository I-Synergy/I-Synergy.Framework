namespace ISynergy.Framework.AspNetCore.Notifications.Models;

/// <summary>
/// The administrator who sends or withdraws a notification.
/// </summary>
/// <param name="UserId">The identifier, or <see langword="null"/> when the sign-in has none that is a <see cref="Guid"/>.</param>
/// <param name="Name">The name, or <see langword="null"/>.</param>
public sealed record NotificationAdministrator(Guid? UserId, string? Name);
