namespace ISynergy.Framework.AspNetCore.Notifications.Options;

/// <summary>
/// The settings for the Apple Push Notification service.
/// </summary>
public class ApplePushOptions
{
    /// <summary>Gets or sets the identifier of the developer team, ten characters.</summary>
    public string? TeamId { get; set; }

    /// <summary>Gets or sets the identifier of the key, ten characters.</summary>
    public string? KeyId { get; set; }

    /// <summary>Gets or sets the content of the <c>.p8</c> file of the key. Secret.</summary>
    public string? PrivateKey { get; set; }

    /// <summary>Gets the bundle identifier per code of an application.</summary>
    public IDictionary<string, string> BundleIds { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or sets a value indicating whether the sandbox is used, for builds that were started from a development
    /// machine. TestFlight and the App Store use production, the default.
    /// </summary>
    public bool UseSandbox { get; set; }
}
