using ISynergy.Framework.EntityFramework.Entities;
using ISynergy.Framework.EntityFramework.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EntityFramework.Fixtures;

[RequiresUnreferencedCode("The model-builder helpers that the fixture applies are reflection based.")]
[RequiresDynamicCode("The model-builder helpers that the fixture applies are reflection based.")]
internal class DecimalPrecisionContext(DbContextOptions<DecimalPrecisionContext> options) : DbContext(options)
{
    public DbSet<PriceEntity> Prices { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configured before the helper runs: the helper must keep it.
        modelBuilder.Entity<PriceEntity>().Property(p => p.Amount).HasColumnType("decimal(10, 2)");

        modelBuilder.ApplyDecimalPrecision("decimal(18, 4)");
    }
}
