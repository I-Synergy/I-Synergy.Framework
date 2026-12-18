# Multi-Tenant Database Patterns

The three tenancy models and their EF Core mechanics. Load this when adding or changing tenant isolation.

## Multi-Tenant Database Patterns

### Approach 1: Shared Database, Shared Schema
```csharp
// Add TenantId to all entities
public abstract class TenantEntity
{
    public Guid TenantId { get; set; }
}

// Global query filter
modelBuilder.Entity<{Entity}>()
    .HasQueryFilter(b => b.TenantId == _currentTenantId);

// Index on TenantId
builder.HasIndex(e => e.TenantId);
```

### Approach 2: Shared Database, Separate Schemas
```csharp
// Use different schemas per tenant
builder.ToTable("{entities}", schema: _tenantSchema);
```

EF Core caches the compiled model per context type, so every tenant would reuse the first tenant's schema. Key the model cache by the tenant schema. The context implements `ITenantContext` (in `{ApplicationName}.Data/Abstractions/`, critical rule 14) and exposes `TenantSchema`:

```csharp
// File: {ApplicationName}.Data/TenantModelCacheKeyFactory.cs
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

public sealed class TenantModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
        => (context.GetType(), (context as ITenantContext)?.TenantSchema, designTime);
}

// Registration: replace the default key factory in the provider options
options.ReplaceService<IModelCacheKeyFactory, TenantModelCacheKeyFactory>();
```

### Approach 3: Separate Databases
```csharp
// Connection string per tenant
var connectionString = _configuration[$"ConnectionStrings:Tenant_{tenantId}"];
```
