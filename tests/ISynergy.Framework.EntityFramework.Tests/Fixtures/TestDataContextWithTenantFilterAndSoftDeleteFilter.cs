// Covers the obsolete delegate overload of ApplyTenantFilters.
#pragma warning disable CS0618
using ISynergy.Framework.EntityFramework.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EntityFramework.Fixtures;
[RequiresUnreferencedCode("The model-builder helpers that the fixture applies are reflection based.")]
[RequiresDynamicCode("The model-builder helpers that the fixture applies are reflection based.")]
internal class TestDataContextWithTenantFilterAndSoftDeleteFilter : TestDataContext
{
    private readonly Func<Guid> _tenantId;

    public TestDataContextWithTenantFilterAndSoftDeleteFilter(DbContextOptions<TestDataContext> options, Func<Guid> tenantId)
        : base(options)
    {
        _tenantId = tenantId;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyTenantFilters(_tenantId);
        modelBuilder.ApplySoftDeleteFilters();
    }
}