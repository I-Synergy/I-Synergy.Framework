namespace ISynergy.Framework.Notifications.Client.Models;

/// <summary>
/// How this installation is registered with the server.
/// </summary>
/// <param name="DeviceId">The identifier of this installation.</param>
/// <param name="AddressHash">A hash of the address it was registered with.</param>
/// <param name="Fingerprint">A hash of what the server was told, to notice a change; <see langword="null"/> before the first time.</param>
/// <param name="RegisteredAt">When the server was told.</param>
internal sealed record NotificationRegistrationState(Guid DeviceId, string? AddressHash = null, string? Fingerprint = null, DateTimeOffset RegisteredAt = default);
