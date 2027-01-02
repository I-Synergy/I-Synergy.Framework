namespace ISynergy.Framework.AspNetCore.Notifications.Options;

/// <summary>
/// The settings for Web Push. The server makes the keys itself and keeps them, encrypted, in its database.
/// </summary>
public class WebPushOptions
{
    /// <summary>
    /// Gets or sets how the makers of browsers reach the owner of this server when something is wrong: an <c>https:</c>
    /// address of a website, or a <c>mailto:</c> address. Web Push is off without it.
    /// </summary>
    public string? Contact { get; set; }

    /// <summary>
    /// Gets or sets the servers that browsers may name as the place to deliver. A server never sends to another address,
    /// because anyone can register one. A name includes its subdomains.
    /// </summary>
    public IReadOnlyList<string> AllowedHosts { get; set; } =
        ["fcm.googleapis.com", "push.services.mozilla.com", "push.apple.com", "notify.windows.com"];
}
