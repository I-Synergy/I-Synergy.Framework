namespace ISynergy.Framework.Notifications.Models;

/// <summary>
/// The text of a notification in one language.
/// </summary>
/// <param name="Title">The title.</param>
/// <param name="Body">The message itself, as plain text. Line breaks are kept.</param>
public sealed record NotificationText(string Title, string Body);
