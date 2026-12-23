# I-Synergy Framework EventSourcing EntityFramework

EF Core implementation of `IEventStore` and `IAggregateRepository` for I-Synergy Event Sourcing.

## Included types

| Type | Purpose |
|------|---------|
| `EventSourcingDbContext` | `DbContext` with `EventStore` and `Snapshots` tables; applies global tenant query filter |
| `EventStore` | `IEventStore` implementation using EF Core with optimistic concurrency |
| `AggregateRepository<TAggregate, TId>` | `IAggregateRepository` implementation using `IEventStore` |
| `IEventTypeResolver` | Resolves CLR types from stored event type names, and returns the names an event type can be stored under |
| `DictionaryEventTypeResolver` | Resolver built from explicit maps: read names plus one write name per type. No reflection |
| `IEventSerializer` | Serializes events to and from the stored JSON payload |
| `JsonSourceGeneratedEventSerializer` | Serializer over source-generated JSON metadata (`IJsonTypeInfoResolver`). Owns its options: PascalCase, case-insensitive reads, not indented. No reflection |

## Registration

Explicit registration (trim- and AOT-safe for events and serialization):

```csharp
[JsonSerializable(typeof(OrderPlaced))]
[JsonSerializable(typeof(OrderShipped))]
public partial class OrderEventJsonContext : JsonSerializerContext { }

services
    .AddMultiTenancyIntegration()  // registers ITenantService
    .AddEventSourcingEntityFramework(
        o => o.UseSqlServer(connectionString),
        OrderEventJsonContext.Default,
        new Dictionary<string, Type>
        {
            [nameof(OrderPlaced)] = typeof(OrderPlaced),
            [nameof(OrderShipped)] = typeof(OrderShipped),
        })
    .AddAggregateRepository<OrderAggregate, Guid>();
```

Scanning registration (eager, at startup; annotated):

```csharp
services
    .AddMultiTenancyIntegration()
    .AddEventSourcingEntityFramework(
        o => o.UseSqlServer(connectionString),
        OrderEventJsonContext.Default,
        typeof(OrderPlaced).Assembly)   // every IDomainEvent type in the named assemblies
    .AddAggregateRepository<OrderAggregate, Guid>();
```

The scan stores each event under its full name. Reads accept the full name and, where the short name is unambiguous
in the scanned assemblies, the short name. Event types in assemblies not named in the call are not found.

## Event type names

- The name written for an event is `IEventTypeResolver.GetTypeName`. The scan and the `DictionaryEventTypeResolver`
  single-map constructor write the key of the type (the full name for a scan).
- A type registered under two keys with the single-map constructor throws at construction. Use the constructor that
  takes explicit write names.
- A type that is not registered cannot be stored: `GetTypeName` throws instead of writing a name that cannot be read back.
- Stored rows are never rewritten. A payload or name written by an earlier version must match one of the names the
  registration accepts.

## Querying by type

`IEventStore.GetEventsByTypeAsync<TEvent>()` returns events of the type stored under any name the type has. The string
overload `GetEventsByTypeAsync(string)` matches exactly one name.

## Tenant guard

The append, snapshot and archive-read methods take a `tenantId` argument and check it against the ambient tenant of
`ITenantService`. The default mode is `TenantGuardModes.Strict`: a different tenant, or no ambient tenant at all, throws
`UnauthorizedAccessException`. Background work sets its tenant with `TenantContext.Use`, or opens an
`EventSourcingSystemScope` for cross-tenant work. `ConfigureEventSourcingTenantGuard` selects `Ambient` (allows calls
without a tenant) or `Off`.

## Trimming and Native AOT

This package is built on EF Core, which is **not** trim or Native AOT compatible, so it does not declare
`IsAotCompatible`. Applications that use it should publish with ReadyToRun (or plain JIT) and without trimming.

Every `AddEventSourcingEntityFramework` overload carries EF Core's contract (`RequiresUnreferencedCode` and
`RequiresDynamicCode`), so the warning appears at the registration call. The overload that takes an explicit event
type map performs no reflection in this package's own code. The overload that takes assemblies scans them by
reflection and is annotated for that reason. EF Core's model building uses reflection in either case.
