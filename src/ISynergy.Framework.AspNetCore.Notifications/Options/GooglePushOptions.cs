namespace ISynergy.Framework.AspNetCore.Notifications.Options;

/// <summary>
/// The settings for Firebase Cloud Messaging.
/// </summary>
public class GooglePushOptions
{
    /// <summary>
    /// Gets or sets the JSON file of the service account, as text. The account needs the role Firebase Cloud Messaging API
    /// Admin. Secret.
    /// </summary>
    public string? ServiceAccount { get; set; }
}
