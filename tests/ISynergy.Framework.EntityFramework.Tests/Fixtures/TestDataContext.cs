using ISynergy.Framework.EntityFramework.Entities;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EntityFramework.Fixtures;

public class TestDataContext : DbContext
{
    [RequiresUnreferencedCode("The EF Core DbContext constructor is not trim compatible and requires dynamic code.")]
    [RequiresDynamicCode("The EF Core DbContext constructor is not trim compatible and requires dynamic code.")]
    public TestDataContext(DbContextOptions<TestDataContext> options)
       : base(options)
    {
    }

    public DbSet<TestEntity> TestEntities { get; set; } = null!;
    public DbSet<TestTenantEntity> TestTenantEntities { get; set; } = null!;
    public DbSet<TestTenantEntityWithIgnoreSoftDelete> TestEntitiesWithIgnoreTenant { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
    }
}
