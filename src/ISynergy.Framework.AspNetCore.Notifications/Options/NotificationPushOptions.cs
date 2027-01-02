namespace ISynergy.Framework.AspNetCore.Notifications.Options;

/// <summary>
/// The push services that reach an application while it is closed. A service without its settings is simply not used.
/// </summary>
/// <remarks>The keys are secrets. Keep them in a vault, never in a file of the repository.</remarks>
public class NotificationPushOptions
{
    /// <summary>Gets the settings for Android.</summary>
    public GooglePushOptions Google { get; } = new();

    /// <summary>Gets the settings for iPhone, iPad and Mac.</summary>
    public ApplePushOptions Apple { get; } = new();

    /// <summary>Gets the settings for Windows.</summary>
    public WindowsPushOptions Windows { get; } = new();

    /// <summary>Gets the settings for browsers.</summary>
    public WebPushOptions Web { get; } = new();

    /// <summary>
    /// Determines whether a secret has a value. Azure App Service passes the text of a reference on when it cannot read the
    /// secret behind it; that is not a value.
    /// </summary>
    internal static bool IsSet([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? value) =>
        !string.IsNullOrWhiteSpace(value) && !value.StartsWith("@Microsoft.KeyVault(", StringComparison.OrdinalIgnoreCase);
}
