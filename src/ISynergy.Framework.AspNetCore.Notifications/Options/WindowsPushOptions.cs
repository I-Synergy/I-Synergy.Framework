namespace ISynergy.Framework.AspNetCore.Notifications.Options;

/// <summary>
/// The settings for the Windows Push Notification Services.
/// </summary>
public class WindowsPushOptions
{
    /// <summary>Gets the credentials per code of an application.</summary>
    public IDictionary<string, WindowsPushCredentials> Applications { get; } = new Dictionary<string, WindowsPushCredentials>(StringComparer.OrdinalIgnoreCase);
}
