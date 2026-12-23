using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.EntityFramework.Extensions;
using Microsoft.EntityFrameworkCore;

namespace ISynergy.Framework.Skills.EntityFramework.Examples;

[RequiresUnreferencedCode("EF Core model building and the ISynergy model helpers use reflection.")]
[RequiresDynamicCode("EF Core model building and the ISynergy model helpers use run-time code generation.")]
public sealed class OrdersDataContext(DbContextOptions<OrdersDataContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    public Guid CurrentTenantId { get; } = AmbientTenant.Id;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

#region entity-framework.model
        modelBuilder.ApplyDecimalPrecision("decimal(18, 4)");
        modelBuilder.ApplyVersioning();
        modelBuilder.ApplySoftDeleteFilters();
        modelBuilder.ApplyTenantFilters(this, context => context.CurrentTenantId);
#endregion

#region entity-framework.configuration
        modelBuilder.ApplyModelBuilderConfigurations([typeof(OrderConfiguration)]);
#endregion

#region entity-framework.concurrency
        modelBuilder.Entity<Order>().Property(order => order.Version).IsConcurrencyToken();
#endregion
    }
}
