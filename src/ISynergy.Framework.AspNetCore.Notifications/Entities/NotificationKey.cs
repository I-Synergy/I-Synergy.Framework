namespace ISynergy.Framework.AspNetCore.Notifications.Entities;

/// <summary>
/// A key that the notification server made for itself, encrypted with the data protection of the application.
/// </summary>
public class NotificationKey
{
    /// <summary>Gets or sets the name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted key.</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>Gets or sets when it was made.</summary>
    public DateTimeOffset CreatedAt { get; set; }
}
