namespace ISynergy.Framework.Notifications.Client.Models;

/// <summary>
/// What this device remembers about a notification.
/// </summary>
/// <param name="Confirmed">Whether the user confirmed it here.</param>
/// <param name="Reported">Whether the server knows that.</param>
/// <param name="SnoozedUntil">Until when it stays hidden.</param>
/// <param name="AnsweredAt">When the user answered, to forget it in the end.</param>
internal sealed record NotificationDeviceState(bool Confirmed, bool Reported, DateTimeOffset? SnoozedUntil, DateTimeOffset AnsweredAt = default);
