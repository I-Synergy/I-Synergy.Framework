// Covers the obsolete delegate overload of ApplyTenantFilters.
#pragma warning disable CS0618
using ISynergy.Framework.EntityFramework.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EntityFramework.Fixtures;

[RequiresUnreferencedCode("The model-builder helpers that the fixture applies are reflection based.")]
[RequiresDynamicCode("The model-builder helpers that the fixture applies are reflection based.")]
internal class TestDataContextWithStaticTenantFilter : TestDataContext
{
    public TestDataContextWithStaticTenantFilter(DbContextOptions<TestDataContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // A static method group as the tenant source.
        modelBuilder.ApplyTenantFilters(StaticTenant.GetTenantId);
    }
}
