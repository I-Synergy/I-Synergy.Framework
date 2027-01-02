namespace ISynergy.Framework.AspNetCore.Notifications.Entities;

/// <summary>
/// The text of a notification in one language.
/// </summary>
public class NotificationTranslation
{
    /// <summary>Gets or sets the notification.</summary>
    public Guid NotificationId { get; set; }

    /// <summary>Gets or sets the two-letter language code.</summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>Gets or sets the title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the message itself.</summary>
    public string Body { get; set; } = string.Empty;
}
