namespace ISynergy.Framework.AspNetCore.Notifications.Models;

/// <summary>
/// An application that receives notifications.
/// </summary>
/// <param name="Code">The code the application sends with its requests.</param>
/// <param name="Name">The name an administrator knows it by.</param>
public sealed record NotificationApplication(string Code, string Name);
