using ISynergy.Framework.EntityFramework.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EntityFramework.Fixtures;

[RequiresUnreferencedCode("The model-builder helpers that the fixture applies are reflection based.")]
[RequiresDynamicCode("The model-builder helpers that the fixture applies are reflection based.")]
internal class TestDataContextWithContextTenantFilter : TestDataContext
{
    public TestDataContextWithContextTenantFilter(DbContextOptions<TestDataContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// The tenant of this context instance. Each instance sets its own value.
    /// </summary>
    public Guid CurrentTenantId { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyTenantFilters(this, context => context.CurrentTenantId);
    }
}
