using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.EntityFramework.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

/// <summary>
/// Checks a caller-supplied tenant identifier against the ambient tenant of <see cref="ITenantService"/>.
/// Shared by <see cref="EventStore"/> and the archive reader, which bypass the EF Core tenant query filter.
/// </summary>
public sealed class EventSourcingTenantGuard
{
    private const string DeniedMessage = "Access to the requested tenant's event streams is not permitted.";

    private static int _warnedWithoutTenant;

    private readonly ITenantService _tenantService;
    private readonly TenantGuardModes _mode;
    private readonly ILogger<EventSourcingTenantGuard> _logger;

    /// <summary>Initializes a new instance of <see cref="EventSourcingTenantGuard"/>.</summary>
    /// <param name="tenantService">The ambient tenant.</param>
    /// <param name="options">The guard options.</param>
    /// <param name="logger">Receives the warning about calls without an ambient tenant. Optional: a host without logging gets no warning.</param>
    public EventSourcingTenantGuard(
        ITenantService tenantService,
        IOptions<EventSourcingTenantGuardOptions> options,
        ILogger<EventSourcingTenantGuard>? logger = null)
    {
        _tenantService = tenantService;
        _mode = options.Value.Mode;
        _logger = logger ?? NullLogger<EventSourcingTenantGuard>.Instance;
    }

    /// <summary>
    /// Throws when the caller may not use <paramref name="tenantId"/> in the current context.
    /// </summary>
    /// <param name="tenantId">The tenant identifier passed by the caller.</param>
    /// <exception cref="UnauthorizedAccessException">
    /// The ambient tenant differs from <paramref name="tenantId"/>, or, in <see cref="TenantGuardModes.Strict"/> mode,
    /// no ambient tenant exists. The message does not name any tenant.
    /// </exception>
    public void EnsureTenantAccess(Guid tenantId)
    {
        if (_mode == TenantGuardModes.Off || EventSourcingSystemScope.IsActive)
            return;

        var ambient = _tenantService.TenantId;

        if (ambient == Guid.Empty)
        {
            if (_mode == TenantGuardModes.Strict)
                throw new UnauthorizedAccessException(DeniedMessage);

            WarnWithoutTenantOnce();
            return;
        }

        if (ambient != tenantId)
            throw new UnauthorizedAccessException(DeniedMessage);
    }

    /// <summary>
    /// Returns whether version numbers may appear in an error message for <paramref name="tenantId"/>. They may when the
    /// caller is the ambient tenant, when a system scope is open, or when the guard is off. Otherwise the message must
    /// not reveal another tenant's versions.
    /// </summary>
    public bool MayRevealVersions(Guid tenantId)
    {
        if (_mode == TenantGuardModes.Off || EventSourcingSystemScope.IsActive)
            return true;

        var ambient = _tenantService.TenantId;
        return ambient != Guid.Empty && ambient == tenantId;
    }

    private void WarnWithoutTenantOnce()
    {
        if (Interlocked.CompareExchange(ref _warnedWithoutTenant, 1, 0) == 0)
            _logger.LogWarning(
                "Event sourcing call without an ambient tenant is allowed. Set EventSourcingTenantGuardOptions.Mode to Strict to refuse it.");
    }
}
