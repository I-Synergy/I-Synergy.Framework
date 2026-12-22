using ISynergy.Framework.Core.Constants;

namespace ISynergy.Framework.AspNetCore.Monitoring.Options;

/// <summary>
/// Options for the monitor SignalR hub.
/// </summary>
public sealed class MonitorSignalROptions
{
    /// <summary>
    /// The authentication scheme that the existing OpenIddict deployments use.
    /// </summary>
    public const string OpenIddictAuthenticationScheme = "OpenIddict.Validation.AspNetCore";

    /// <summary>
    /// Gets or sets the authentication scheme that a client must authenticate with to connect to the hub.
    /// Defaults to <see cref="OpenIddictAuthenticationScheme"/>, so an application that already uses OpenIddict
    /// validation keeps working unchanged. An application that uses another scheme (for example JWT bearer) sets
    /// its name here. Set to <see langword="null"/> to require authentication with the application's default scheme.
    /// </summary>
    public string? AuthenticationScheme { get; set; } = OpenIddictAuthenticationScheme;

    /// <summary>
    /// Gets or sets a value indicating whether a connection is closed when the authentication that opened it expires.
    /// Defaults to <see langword="true"/>. The expiry comes from the authentication ticket; a client reconnects with a
    /// fresh token. Set to <see langword="false"/> to keep connections open past expiry.
    /// </summary>
    public bool CloseOnAuthenticationExpiration { get; set; } = true;

    /// <summary>
    /// Gets or sets the claim type that carries the tenant identifier of a connected user.
    /// Set it to the same value as <c>TenantResolutionOptions.TenantIdClaimType</c> when the application uses
    /// tenant resolution with a different claim. Defaults to <see cref="Claims.TenantId"/> (<c>"tenant"</c>).
    /// </summary>
    public string TenantIdClaimType { get; set; } = Claims.TenantId;

    /// <summary>
    /// Gets or sets a value indicating whether the hub sends server exception details to clients.
    /// Defaults to <see langword="false"/>; enable it only while debugging.
    /// </summary>
    public bool EnableDetailedErrors { get; set; }
}
