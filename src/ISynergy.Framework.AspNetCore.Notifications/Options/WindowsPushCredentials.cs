namespace ISynergy.Framework.AspNetCore.Notifications.Options;

/// <summary>
/// What Partner Center gives out for one application in the Microsoft Store.
/// </summary>
public class WindowsPushCredentials
{
    /// <summary>Gets or sets the Package SID, which starts with <c>S-1-15-2-</c>.</summary>
    public string? PackageSid { get; set; }

    /// <summary>Gets or sets the client secret of the app registration behind it. Secret.</summary>
    public string? ClientSecret { get; set; }
}
