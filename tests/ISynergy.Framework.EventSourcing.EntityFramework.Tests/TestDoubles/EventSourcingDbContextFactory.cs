using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles;

/// <summary>
/// Creates isolated <see cref="EventSourcingDbContext"/> instances backed by the
/// EF Core in-memory provider. Each call produces a fresh database.
/// </summary>
internal static class EventSourcingDbContextFactory
{
    [RequiresUnreferencedCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
    [RequiresDynamicCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
    public static EventSourcingDbContext Create(TestTenantService tenantService)
    {
        var options = new DbContextOptionsBuilder<EventSourcingDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new EventSourcingDbContext(options, tenantService);
    }
}
