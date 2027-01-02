using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.Core.Constants;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.AspNetCore.Notifications.Options;

/// <summary>
/// What an application sets to send notifications.
/// </summary>
public class NotificationServerOptions
{
    /// <summary>
    /// Gets or sets the authorization policy of the administrators who may send notifications. Required: without it nobody
    /// can open the page.
    /// </summary>
    public string AdministratorPolicy { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the authentication scheme that reads the access tokens of the applications. <see langword="null"/>, the
    /// default, uses the scheme of the monitor hub, which is OpenIddict validation unless it was changed.
    /// </summary>
    public string? AuthenticationScheme { get; set; }

    /// <summary>Gets or sets the claim that carries the identifier of the user. Defaults to <see cref="Claims.Subject"/>.</summary>
    public string UserIdClaimType { get; set; } = Claims.Subject;

    /// <summary>Gets or sets the languages a notification can be written in, as two-letter codes. English is always required.</summary>
    public IReadOnlyList<string> Languages { get; set; } = ["en", "nl", "de", "fr", "es", "ar"];

    /// <summary>
    /// Gets or sets the websites a button may open, for example <c>example.com</c>, which includes <c>www.example.com</c>.
    /// Empty, the default, allows none.
    /// </summary>
    public IReadOnlyList<string> AllowedLinkHosts { get; set; } = [];

    /// <summary>
    /// Gets or sets how long a notification and its confirmations are kept after it ended or was withdrawn, and how long a
    /// device is kept after the application was opened on it. Defaults to 180 days.
    /// </summary>
    public TimeSpan RetentionPeriod { get; set; } = TimeSpan.FromDays(180);

    /// <summary>
    /// Gets or sets how many requests one network address can make per minute. It needs <c>UseRateLimiter</c> in the
    /// pipeline, after the real address of the caller is known. Defaults to 300.
    /// </summary>
    public int RequestsPerMinute { get; set; } = 300;

    /// <summary>
    /// Gets or sets the CORS policy for browser applications on another origin. <see langword="null"/>, the default,
    /// leaves it to the default policy of the application.
    /// </summary>
    public string? CorsPolicy { get; set; }

    /// <summary>Gets the type that tells who can receive notifications.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    internal Type? AudienceProviderType { get; private set; }

    /// <summary>Gets the type that records what administrators do.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    internal Type? AuditorType { get; private set; }

    /// <summary>Sets where the applications and users come from. Required.</summary>
    /// <typeparam name="TProvider">The implementation. It is created per scope.</typeparam>
    public void UseAudiences<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TProvider>()
        where TProvider : class, INotificationAudienceProvider => AudienceProviderType = typeof(TProvider);

    /// <summary>Records in the audit trail of the application who sent or withdrew a notification.</summary>
    /// <typeparam name="TAuditor">The implementation. It is created per scope.</typeparam>
    public void UseAuditor<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TAuditor>()
        where TAuditor : class, INotificationAuditor => AuditorType = typeof(TAuditor);
}
