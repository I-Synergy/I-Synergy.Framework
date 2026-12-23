---
name: isynergy-framework-entity-framework
description: "I-Synergy Framework: Use when a project uses the ISynergy.Framework.EntityFramework package (I-Synergy.Framework.EntityFramework) for EF Core base entities, multi-tenant or soft-delete query filters, decimal precision, model configuration discovery, concurrency or paging helpers. Typical requests - derive entities from BaseEntity or BaseTenantEntity, call ApplyTenantFilters, ApplySoftDeleteFilters, ApplyVersioning, ApplyDecimalPrecision or ApplyModelBuilderConfigurations in OnModelCreating, page a query with ToPage, or fix a filter or concurrency problem. Key type names - BaseEntity, BaseTenantEntity, ModelBuilderExtensions, QueryableExtensions, IgnoreSoftDeleteAttribute, IgnoreVersioningAttribute, TenantAwareAttribute."
---

# Entity Framework

## Package

- `I-Synergy.Framework.EntityFramework` (NuGet id). It references `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, which brings EF Core and the ASP.NET Core Identity EF Core assembly with it.
- Targets net10.0 and net11.0.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`, for example `2026.11207.11459`). Unreleased changes for this package. Breaking:

- `ModelBuilderExtensions.ApplyModelBuilderConfigurations(ModelBuilder, Assembly[])` is removed. Use the overload that takes `IReadOnlyList<Type>` and list the configuration types.
- `DbContextExtensions` (`ExistsAsync`, `GetItemByIdAsync`, `RemoveItemAsync`) is removed. Use `DbSet<T>` primitives on the context.
- Changed: `ApplyDecimalPrecision` keeps a column type configured earlier (it used to overwrite it).

Unreleased additions: `ApplyTenantFilters(modelBuilder, context, tenantId)` takes the tenant from the context instance, and `CountPagesAsync(pageSize, cancellationToken)` counts pages without blocking.

The package readme still describes repository-style helpers; it is out of date.

## Base entities

- `BaseEntity` (namespace `ISynergy.Framework.EntityFramework.Base`): abstract. Adds `Memo`, `CreatedDate`, `ChangedDate`, `CreatedBy`, `ChangedBy`. It inherits `Version` and `IsDeleted` from `ISynergy.Framework.Core.Base.BaseClass`. It has no key; declare the key on each entity.
- `BaseTenantEntity`: adds `Guid TenantId` and is marked `[TenantAware("TenantId")]`.

<!-- example: entity-framework.entity -->
```csharp
public sealed class Order : BaseTenantEntity
{
    public int OrderId { get; set; }

    public string CustomerId { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}
```

The library never sets the audit fields. Set `CreatedDate`, `CreatedBy` and the others yourself, or with a save interceptor.

## Configure the model

All helpers are `ModelBuilder` extensions in `ISynergy.Framework.EntityFramework.Extensions`. They use reflection and expression trees, so they are not Native AOT-safe. Call them from `OnModelCreating`, after `base.OnModelCreating`.

<!-- example: entity-framework.model -->
```csharp
modelBuilder.ApplyDecimalPrecision("decimal(18, 4)");
modelBuilder.ApplyVersioning();
modelBuilder.ApplySoftDeleteFilters();
modelBuilder.ApplyTenantFilters(this, context => context.CurrentTenantId);
```

- `ApplyDecimalPrecision(string = "decimal(38, 10)")` sets the column type of every `decimal` and `decimal?` property that has no column type yet. It keeps a precision configured earlier.
- `ApplyVersioning()` gives every `IEntity` (not marked `[IgnoreVersioning]`) a default `Version` of 1. It does not make `Version` a concurrency token. Add that yourself (see below).
- `ApplySoftDeleteFilters()` adds the query filter `!IsDeleted` to every `IEntity` not marked `[IgnoreSoftDelete]`. `Remove` still deletes the row; set `IsDeleted` yourself.
- `ApplyTenantFilters(Func<Guid>)` is obsolete. It adds the query filter `tenantId() != Guid.Empty && TenantId == tenantId()` to every `ITenantEntity`. An empty tenant matches no rows, so rows stored with `Guid.Empty` are never visible to a tenantless context. The delegate is called on each query, but the model is built once per context type, so whatever the delegate captures is fixed at that first build.
- `ApplyTenantFilters(this, context => context.CurrentTenantId)` (call it from `OnModelCreating` with `this`) applies the same filter, and reads the tenant from the context instance that runs each query, so each context filters by its own tenant. `CurrentTenantId` is a property of your context, for example one that returns the tenant of an injected scoped service.

Configuration classes:

<!-- example: entity-framework.configuration -->
```csharp
modelBuilder.ApplyModelBuilderConfigurations([typeof(OrderConfiguration)]);
```

The configuration class implements `IEntityTypeConfiguration<Order>`:

<!-- example: entity-framework.configuration-class -->
```csharp
public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.HasKey(order => order.OrderId);
        builder.Property(order => order.CustomerId).HasMaxLength(64);
    }
}
```

Optimistic concurrency on `Version` needs an explicit token. The library does not add one, and the value is not incremented for you:

<!-- example: entity-framework.concurrency -->
```csharp
modelBuilder.Entity<Order>().Property(order => order.Version).IsConcurrencyToken();
```

Increment `Version` in code each time you change the row (see the soft-delete example below).

## Data access

Use the context's `DbSet` directly, with `FirstOrDefaultAsync`, `Add`, `Remove` and `SaveChangesAsync`:

<!-- example: entity-framework.insert -->
```csharp
var order = new Order
{
    TenantId = AmbientTenant.Id,
    CustomerId = customerId,
    Amount = amount,
};
dataContext.Orders.Add(order);
await dataContext.SaveChangesAsync(cancellationToken);
return order.OrderId;
```

The tenant filter does not set `TenantId` on insert, so set it yourself.

Soft delete sets the flag and bumps the version. The filter then hides the row from later queries:

<!-- example: entity-framework.soft-delete -->
```csharp
Order? order = await dataContext.Orders.FirstOrDefaultAsync(o => o.OrderId == orderId, cancellationToken);
if (order is null)
    return false;

order.IsDeleted = true;
order.Version++;
return await dataContext.SaveChangesAsync(cancellationToken) > 0;
```

Paging uses the ordered overload. The overload without a key does not order, and EF Core then returns pages in no defined order.

<!-- example: entity-framework.paging -->
```csharp
return await dataContext.Orders
    .ToPage(order => order.OrderId, pageIndex, pageSize)
    .ToListAsync(cancellationToken);
```

`CountPagesAsync(pageSize, cancellationToken)` counts the pages asynchronously. `CountPages(pageSize)` is synchronous and takes no cancellation token; prefer the async one.

## Behavior that surprises

- Tenant delegate lifetime: EF Core caches the model per context type, so `OnModelCreating` runs once and the delegate's target is kept for the life of the model. A delegate that captures a scoped tenant source keeps the first context's source for every later context, so a second tenant sees the first tenant's rows. The delegate overload is safe only with ambient state (a static or `AsyncLocal` value), and is obsolete (CS0618). Use the context overload.
- EF Core keeps one unnamed query filter per entity type. A later unnamed `HasQueryFilter(...)` in your own `OnModelCreating` replaces the filter these helpers set, and the tenant or soft-delete filter is silently lost. Call the helpers last, or use named filters.
- The tenant filter applies to queries only. Set `TenantId` from the current tenant when you insert, and check it in your own code before saving.
- `IgnoreSoftDeleteAttribute` and `IgnoreVersioningAttribute` are class-level opt-outs for the two helpers above.
- `ApplyModelBuilderConfigurations(IReadOnlyList<Type>)` uses `dynamic` and is annotated `RequiresDynamicCode`. Earlier CHANGELOG entries call it AOT-safe; it is not. For Native AOT, use compiled models (`dotnet ef dbcontext optimize`).
- `ToPage(pageIndex, pageSize)` without a key does not order the query. Use the ordered overload.
- `CountPages` is synchronous (see above).
- The event types (`EntityInsertedEvent<T>`, `EntityUpdatedEvent<T>`, `EntityDeletedEvent<T>`) are plain carriers. Nothing in the package raises them.

## Checklist

- Each entity declares its key, and sets its own audit fields.
- Helpers are called in `OnModelCreating`, after `base.OnModelCreating`, and no unnamed `HasQueryFilter` follows them.
- The tenant filter uses the context overload, not the obsolete delegate overload.
- Every update of a concurrency-token row increments `Version`.
- Paged queries are ordered.
