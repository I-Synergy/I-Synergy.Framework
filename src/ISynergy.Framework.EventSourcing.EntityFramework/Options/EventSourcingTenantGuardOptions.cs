using ISynergy.Framework.EventSourcing.Enumerations;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Options;

/// <summary>
/// Options for the tenant check that the event store and the archive reader apply to the tenant identifier they receive.
/// </summary>
public sealed class EventSourcingTenantGuardOptions
{
    /// <summary>
    /// Gets or sets the guard mode. The default is <see cref="TenantGuardModes.Strict"/>: a call without an ambient
    /// tenant needs an <see cref="Services.EventSourcingSystemScope"/>.
    /// </summary>
    public TenantGuardModes Mode { get; set; } = TenantGuardModes.Strict;
}
