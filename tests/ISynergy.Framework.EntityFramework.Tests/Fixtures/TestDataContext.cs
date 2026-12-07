using ISynergy.Framework.EntityFramework.Entities;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EntityFramework.Fixtures;

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

public class TestDataContext : DbContext
{
    [RequiresUnreferencedCode("The EF Core DbContext constructor is not trim compatible and requires dynamic code.")]
    [RequiresDynamicCode("The EF Core DbContext constructor is not trim compatible and requires dynamic code.")]
    public TestDataContext(DbContextOptions<TestDataContext> options)
       : base(options)
    {
    }

    public DbSet<TestEntity> TestEntities { get; set; }
    public DbSet<TestTenantEntity> TestTenantEntities { get; set; }
    public DbSet<TestTenantEntityWithIgnoreSoftDelete> TestEntitiesWithIgnoreTenant { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
    }
}
