using ISynergy.Framework.Notifications.Enumerations;

namespace ISynergy.Framework.Notifications.Models;

/// <summary>
/// What the server can send to a closed application. An application asks this first, so that it never asks the user for
/// permission in vain.
/// </summary>
/// <param name="Services">The push services that the server can use for the application.</param>
/// <param name="WebPublicKey">The key a browser needs to subscribe, as base64url; <see langword="null"/> without Web Push.</param>
public sealed record NotificationPushSettings(IReadOnlyList<NotificationPushServices> Services, string? WebPublicKey);
