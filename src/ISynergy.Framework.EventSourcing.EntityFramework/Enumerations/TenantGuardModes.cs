namespace ISynergy.Framework.EventSourcing.Enumerations;

/// <summary>
/// Controls how the event store checks a caller-supplied tenant identifier against the ambient tenant.
/// </summary>
/// <remarks>
/// The values are bound from configuration by name. Never renumber them.
/// </remarks>
public enum TenantGuardModes
{
    /// <summary>
    /// The default. A caller whose tenant identifier differs from the ambient tenant is refused, unless a
    /// <see cref="ISynergy.Framework.EventSourcing.EntityFramework.Services.EventSourcingSystemScope"/> is open.
    /// When no ambient tenant exists (<c>Guid.Empty</c>), the call is allowed and a warning is logged once per process.
    /// </summary>
    Ambient = 0,

    /// <summary>
    /// As <see cref="Ambient"/>, and also refuses calls when no ambient tenant exists and no system scope is open.
    /// This is the planned default for the next major version.
    /// </summary>
    Strict = 1,

    /// <summary>
    /// Disables the check. The tenant identifier passed by the caller is trusted, as in earlier versions.
    /// </summary>
    Off = 2,
}
