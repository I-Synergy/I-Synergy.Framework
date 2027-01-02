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
    /// Gets or sets the claim type that carries the identifier of a connected user. Identity servers that follow
    /// OpenID Connect use <see cref="Claims.Subject"/>. Defaults to <see cref="Claims.UserId"/> (<c>"user"</c>).
    /// </summary>
    public string UserIdClaimType { get; set; } = Claims.UserId;

    /// <summary>
    /// Gets or sets the claim type that carries the name of a connected user, which the presence events announce.
    /// Defaults to <see cref="Claims.Username"/> (<c>"username"</c>).
    /// </summary>
    public string UsernameClaimType { get; set; } = Claims.Username;

    /// <summary>
    /// Gets or sets a value indicating whether a user must belong to a tenant. When <see langword="true"/> (the
    /// default), a token without the user, tenant or name claim is refused. When <see langword="false"/>, the
    /// connection joins the groups it has a claim for.
    /// </summary>
    public bool RequireTenant { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether connections without a signed-in user are accepted. Such a connection
    /// never joins a user or tenant group; it only joins the groups of the registered
    /// <see cref="Abstractions.IMonitorGroupProvider"/> services. Defaults to <see langword="false"/>.
    /// </summary>
    public bool AllowAnonymous { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the other connections of a tenant are told when a user connects or
    /// disconnects. Defaults to <see langword="true"/>.
    /// </summary>
    public bool AnnouncePresence { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the hub sends server exception details to clients.
    /// Defaults to <see langword="false"/>; enable it only while debugging.
    /// </summary>
    public bool EnableDetailedErrors { get; set; }
}
