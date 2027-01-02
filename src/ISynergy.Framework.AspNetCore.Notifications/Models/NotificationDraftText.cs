namespace ISynergy.Framework.AspNetCore.Notifications.Models;

/// <summary>
/// The text of a draft in one language.
/// </summary>
public sealed class NotificationDraftText
{
    /// <summary>Gets or sets the title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the message itself.</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether nothing was filled in.</summary>
    public bool IsEmpty => string.IsNullOrWhiteSpace(Title) && string.IsNullOrWhiteSpace(Body);
}
