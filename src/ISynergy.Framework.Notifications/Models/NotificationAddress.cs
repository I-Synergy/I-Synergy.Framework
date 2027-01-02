using ISynergy.Framework.Notifications.Enumerations;

namespace ISynergy.Framework.Notifications.Models;

/// <summary>
/// Where a push service reaches one installation of an application.
/// </summary>
/// <param name="Service">The push service.</param>
/// <param name="Value">The token (Google, Apple) or the address (Windows, Web) that the service gave out.</param>
/// <param name="PublicKey">Web only: the public key of the browser, as base64url.</param>
/// <param name="Secret">Web only: the secret that the browser shares with the server, as base64url.</param>
public sealed record NotificationAddress(NotificationPushServices Service, string Value, string? PublicKey = null, string? Secret = null);
