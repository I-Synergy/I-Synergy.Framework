# I-Synergy Framework EventSourcing EntityFramework

EF Core implementation of `IEventStore` and `IAggregateRepository` for I-Synergy Event Sourcing.

## Included types

| Type | Purpose |
|------|---------|
| `EventSourcingDbContext` | `DbContext` with `EventStore` and `Snapshots` tables; applies global tenant query filter |
| `EfEventStore` | `IEventStore` implementation using EF Core with optimistic concurrency |
| `EfAggregateRepository<TAggregate, TId>` | `IAggregateRepository` implementation using `IEventStore` |
| `IEventTypeResolver` | Resolves CLR types from stored event type names for deserialization |
| `DefaultEventTypeResolver` | Default resolver — scans loaded assemblies by full type name |

## Registration

```csharp
services
    .AddMultiTenancyIntegration()  // registers ITenantService
    .AddEventSourcingEntityFramework(o => o.UseSqlServer(connectionString))
    .AddAggregateRepository<OrderAggregate, Guid>();
```

## Trimming and Native AOT

This package is built on EF Core, which is **not** trim or Native AOT compatible, so it does not declare
`IsAotCompatible`. Applications that use it should publish with ReadyToRun (or plain JIT) and without trimming.

Both `AddEventSourcingEntityFramework` overloads are annotated with `RequiresUnreferencedCode` and
`RequiresDynamicCode`, so the warning appears at the registration call. The overload that takes a
`JsonSerializerContext` and an event type map uses source-generated JSON and a dictionary type resolver, so this
package's own serialization and type resolution do not use reflection; EF Core's model building still does. The
default overload additionally relies on `JsonReflectionEventSerializer` and `DefaultEventTypeResolver`.
