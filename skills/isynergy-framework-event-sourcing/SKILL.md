---
name: isynergy-framework-event-sourcing
description: "I-Synergy Framework: Use when a project stores aggregates as domain events with ISynergy.Framework.EventSourcing, its EntityFramework event store (AggregateRepository, snapshots, EF Core tables) and the cold-tier archive (ISynergy.Framework.EventSourcing.Storage with the Azure Blob or AWS S3 provider). Typical requests - define an aggregate root or domain event, AddEventSourcingEntityFramework, AddAggregateRepository, IEventStore, IAggregateRepository, snapshots, archive old events to Azure Blob or S3, read the full history of a stream, EventArchive settings, optimistic concurrency conflicts. Key types - AggregateRoot, IDomainEvent, IEventStore, IAggregateRepository, EventRecord, Snapshot, IEventArchiver, IEventArchiveReader, DictionaryAggregateFactory."
---

# Event sourcing

## Packages

- `ISynergy.Framework.EventSourcing`: abstractions and base types (`AggregateRoot<TId>`, `IDomainEvent`, `IEventStore`, `IAggregateRepository<TAggregate, TId>`, `EventRecord`, `Snapshot`). It registers nothing.
- `ISynergy.Framework.EventSourcing.EntityFramework`: `EventSourcingDbContext` (schema `events`: `EventStore`, `Snapshots`, `EventArchiveIndex`), `EventStore`, `AggregateRepository`, the JSON event serializer and the event type resolver. Registers through `AddEventSourcingEntityFramework` and `AddAggregateRepository`.
- `ISynergy.Framework.EventSourcing.Storage`: the archive job (`IEventArchiver`, `EventArchiver`), the reader (`IEventArchiveReader`) and `DictionaryAggregateFactory`. Registers through `AddEventArchiving`.
- `ISynergy.Framework.EventSourcing.Storage.Azure`: one Blob container per tenant. Registers `IEventArchiveStorage` through `AddAzureEventArchiveStorage()`.
- `ISynergy.Framework.EventSourcing.Storage.S3`: one bucket per tenant (AWS S3 or S3-compatible). Registers `IEventArchiveStorage` through `AddS3EventArchiveStorage(bucketNamePrefix)`.

Install the core, the EF store, and optionally the archive packages with one storage provider. Targets net10.0 and net11.0.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). Check the installed package's CHANGELOG entry before relying on a detail below. Breaking changes in the CHANGELOG `Unreleased` section that affect these packages:

- `AddEventSourcingEntityFramework(optionsAction)` is removed. Use the overload with a `JsonSerializerContext` and the event assemblies, or the one with an explicit type map.
- `DefaultEventTypeResolver` and `JsonReflectionEventSerializer` are removed.
- `AddEventArchiving(configuration)` and `ReflectionAggregateFactory` are removed. Use `AddEventArchiving(configuration, factories)` with `DictionaryAggregateFactory.Register<TAggregate>`.
- Archive counts changed: a stream that was skipped is no longer counted in `StreamsArchived`.

## Register

Usings for the snippets below:

<!-- example: event-sourcing.usings -->
```csharp
using System.Diagnostics.CodeAnalysis;
using Amazon.Runtime;
using Amazon.S3;
using Azure.Core;
using Azure.Storage.Blobs;
using ISynergy.Framework.EventSourcing.Abstractions.Aggregates;
using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.EntityFramework.Extensions;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.Models;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;
using ISynergy.Framework.EventSourcing.Storage.Azure.Extensions;
using ISynergy.Framework.EventSourcing.Storage.Extensions;
using ISynergy.Framework.EventSourcing.Storage.S3.Extensions;
using ISynergy.Framework.EventSourcing.Storage.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
```

The event store needs an `ITenantService` in DI (from the application, for example the one from `ISynergy.Framework.AspNetCore.MultiTenancy`). Pass the EF Core provider in the options action. The example uses the in-memory provider only so that it compiles; use your own provider in an application. Both registration overloads are annotated `RequiresUnreferencedCode` and `RequiresDynamicCode` (EF Core's limits), so the examples carry the same attributes on the method that calls them. A trimmed app still needs EF Core's trim-unsafe paths and cannot use this store under Native AOT:

<!-- example: event-sourcing.registration -->
```csharp
services.AddEventSourcingEntityFramework(
    options => options.UseInMemoryDatabase("events"),
    OrderJsonContext.Default,
    typeof(OrderPlaced).Assembly);
services.AddAggregateRepository<Order, Guid>();
```

The repository is scoped. The event store, the snapshot store and the serializer are registered by `AddEventSourcingEntityFramework`. The `EventSourcingDbContext` is scoped; do not use `AddDbContextPool`.

## Aggregates and events

An aggregate derives from `AggregateRoot<TId>`, with a public parameterless constructor. `Apply` raises an event and queues it. `When` changes state; the repository calls it while replaying history, so it must not raise events. `Id` must be set in `When`.

<!-- example: event-sourcing.aggregate -->
```csharp
/// <summary>An order whose state is rebuilt from OrderPlaced events.</summary>
public sealed class Order : AggregateRoot<Guid>
{
    /// <summary>Gets the amount of the order.</summary>
    public decimal Amount { get; private set; }

    /// <summary>Places the order. Raises OrderPlaced; the repository persists it.</summary>
    public void Place(Guid orderId, decimal amount)
    {
        if (Id != Guid.Empty)
            throw new InvalidOperationException("The order was already placed.");

        Apply(new OrderPlaced(Guid.NewGuid(), DateTimeOffset.UtcNow, orderId, amount));
    }

    /// <inheritdoc />
    protected override void When(IDomainEvent @event)
    {
        if (@event is OrderPlaced placed)
        {
            Id = placed.OrderId;
            Amount = placed.Amount;
        }
    }

    /// <inheritdoc />
    public override string GetSnapshotData() => JsonSerializer.Serialize(Amount, OrderJsonContext.Default.Decimal);

    /// <inheritdoc />
    public override void RestoreState(string json) => Amount = JsonSerializer.Deserialize(json, OrderJsonContext.Default.Decimal);
}
```

Events implement `IDomainEvent` (`EventId` and `OccurredAt`). The example uses a positional record:

<!-- example: event-sourcing.event -->
```csharp
/// <summary>Raised when an order is placed.</summary>
public sealed record OrderPlaced(Guid EventId, DateTimeOffset OccurredAt, Guid OrderId, decimal Amount) : IDomainEvent;
```

Every event type and every snapshot state type must be declared on a `JsonSerializerContext`. The serializer fails for an undeclared type:

<!-- example: event-sourcing.json-context -->
```csharp
/// <summary>Source-generated JSON metadata for the events and the snapshot state of Order.</summary>
[JsonSerializable(typeof(OrderPlaced))]
[JsonSerializable(typeof(decimal))]
public sealed partial class OrderJsonContext : JsonSerializerContext
{
}
```

The event type name stored in `EventStore` is the full type name (scan overload) or the key of the type map. Renaming an event type breaks loading unless the old name is kept as a read name in the map.

## Save and load

Load and save through `IAggregateRepository<TAggregate, TId>`. `LoadAsync` returns `null` when the aggregate has no events and no snapshot. `SaveAsync` does nothing when there are no uncommitted events.

<!-- example: event-sourcing.repository -->
```csharp
var order = await repository.LoadAsync(orderId, cancellationToken) ?? new Order();
order.Place(orderId, amount);
await repository.SaveAsync(order, cancellationToken);
```

`IEventStore` reads the hot tier only. Use it for diagnostics or projections that accept the archive boundary:

<!-- example: event-sourcing.hot-events -->
```csharp
return await store.GetEventsForAggregateAsync(nameof(Order), orderId, cancellationToken: cancellationToken);
```

## Tenant guard

The event store (`AppendEventAsync`, `AppendEventsAsync`, `SaveSnapshotAsync`) and the archive reader (`GetFullHistoryAsync`) take a `tenantId` argument and bypass the EF Core tenant filter. Before they read or write, they check that `tenantId` is the ambient tenant of `ITenantService`. The check is set with `ConfigureEventSourcingTenantGuard`:

- `Strict` (the default): a `tenantId` that differs from the ambient tenant throws `UnauthorizedAccessException`, and so does a call with no ambient tenant (`Guid.Empty`), unless a system scope is open.
- `Ambient`: opt-in for migration. A different tenant is refused, but a call with no ambient tenant is allowed and a warning is logged once per process.
- `Off`: the old behaviour, with no check. Use it only while a host migrates.

The exception message never names a tenant. A concurrency conflict or a snapshot conflict shows the stored version only to the ambient tenant that owns the stream; any other caller gets a message without versions.

<!-- example: event-sourcing.tenant-guard -->
```csharp
services.ConfigureEventSourcingTenantGuard(o => o.Mode = TenantGuardModes.Ambient);
```

Cross-tenant work (a projection, an administrative tool) opens an `EventSourcingSystemScope`. It is an `IDisposable` held in an `AsyncLocal`, so it flows into the awaited calls inside it and is restored when disposed. Its opening is logged with the reason, which must not contain personal data or tenant identifiers. Do not open a system scope in code that serves a user request:

<!-- example: event-sourcing.system-scope -->
```csharp
using (EventSourcingSystemScope.Begin("order history projection", logger))
{
    return await reader.GetFullHistoryAsync(tenantId, nameof(Order), orderId, cancellationToken);
}
```

`EventArchiver` is a trusted cross-tenant job and is not guarded. Run it from a host that owns its schedule, never from a request.

Upgrade notes: Workers, seeders and projections that run without a tenant must open a system scope or set the tenant with `TenantContext.Use`. `EventStore` keeps its four-argument constructor (mode `Strict`) and gains a five-argument one that takes an `EventSourcingTenantGuard`. `EventArchiveReader` now takes an `EventSourcingTenantGuard` as its third constructor argument; constructing it by hand must pass one. Registration through DI is unchanged.

## Archive old events

The archive moves events older than the retention window to blob storage. It writes a snapshot at the archive boundary first, so the repository can still load the aggregate. Settings are read from the `EventArchive` section:

```json
{
  "EventArchive": {
    "RetentionDays": 180,
    "BatchSize": 100
  }
}
```

`RetentionDays` (default 180) selects events by timestamp. `BatchSize` (default 100) caps the number of streams archived per run; a stream that is skipped or fails does not count, so the run goes on to the next one. A run stops after 100 consecutive failed uploads (or `BatchSize`, when that is larger). Archive downloads take the storage path that the archive recorded, and they reject any path that is not a plain relative path: empty or over 1024 characters, a leading `/`, `..` or `.` or empty segments, backslashes, a `:`, `?`, `#`, or a control character. Such a path throws `ArgumentException` before any request is sent. Register the blob provider, then the archive, then run the job on a schedule:

<!-- example: event-sourcing.archive-azure -->
```csharp
services.AddSingleton(new BlobServiceClient(serviceUri, credential));
services.AddAzureEventArchiveStorage();
```

<!-- example: event-sourcing.archive-s3 -->
```csharp
services.AddSingleton(new AmazonS3Client(
    new BasicAWSCredentials(accessKey, secretKey),
    new AmazonS3Config { ServiceURL = serviceUrl, ForcePathStyle = true }));
services.AddS3EventArchiveStorage("archive");
```

<!-- example: event-sourcing.archive-registration -->
```csharp
var factories = new Dictionary<string, Func<AggregateRoot<Guid>>>();
DictionaryAggregateFactory.Register<Order>(factories);
services.AddEventArchiving(configuration, factories);
```

The archiver is scoped; create a scope for each run:

<!-- example: event-sourcing.archive-job -->
```csharp
await using var scope = services.CreateAsyncScope();
var archiver = scope.ServiceProvider.GetRequiredService<IEventArchiver>();

return await archiver.ArchiveOldEventsAsync(cancellationToken);
```

To read everything for one stream, archived segments included, use the reader. It merges the cold segments with the hot events, one event per version:

<!-- example: event-sourcing.full-history -->
```csharp
return await reader.GetFullHistoryAsync(tenantId, nameof(Order), orderId, cancellationToken);
```

Blob paths are `{streamType}/{streamId}/{versionFrom}-{versionTo}.json`. Azure uses one container per tenant, named by the lowercase tenant GUID. S3 uses one bucket per tenant, named `{bucketNamePrefix}-{tenantId}`; `AddS3EventArchiveStorage(prefix, o => o.ExpectedBucketOwner = accountId)` makes S3 refuse object reads and writes on a bucket that another account owns. The prefix must be lowercase letters, digits and hyphens, and short enough for the 63-character bucket limit (at most 26 characters). The prefix is not validated in code.

## Behavior that surprises

- **Archiving needs state in the snapshot.** `AggregateRoot.GetSnapshotData()` throws `NotSupportedException` by default and `RestoreState` does nothing. The archiver skips a stream whose aggregate does not override `GetSnapshotData` (its events stay hot and an error is logged). It also restores a fresh aggregate from the snapshot it is about to write and skips the stream unless the same data comes back. Override both methods and make `RestoreState` read everything `GetSnapshotData` writes.
- **Archived events leave the hot tier.** After a run, `IEventStore.GetEventsForAggregateAsync`, `GetEventsByTypeAsync` and `GetEventsSinceAsync` return only the events that remain. Type and time queries never include archived events. Use `IEventArchiveReader.GetFullHistoryAsync` for a complete stream.
- **Only the leading run of old events is archived.** The archiver takes the events from the first version onward while they are older than the cutoff. A recent event stops the run, so later old events stay hot; timestamps need not increase with the version.
- **Concurrency.** `AppendEventAsync` and `AppendEventsAsync` check the current version before inserting. A race that passes the check is stopped by the unique index on `(TenantId, AggregateId, AggregateVersion)`, and the loser gets an EF Core `DbUpdateException`, not the `InvalidOperationException` of the check. Catch both when retrying a command.
- **Saving is atomic.** `SaveAsync` appends the uncommitted events with `IEventStore.AppendEventsAsync`, which writes them in one save: all are stored or none is. A failed save leaves the aggregate `Version` unchanged, so the same instance can be saved again once the cause is fixed. The `IEventStore` default of `AppendEventsAsync` appends one event at a time and is not atomic; a custom store should override it.
- **Tenants.** `AggregateRepository` writes with `ITenantService.TenantId`, and the hot-tier reads are filtered by the same value. `IEventStore.AppendEventAsync` takes the tenant explicitly. The archive job runs across all tenants and passes each row's tenant to the storage provider. Azure and S3 use one container or bucket per tenant, so the tenant must reach the storage provider with each archived segment.
- **Snapshots are per aggregate type.** `AggregateRepository.LoadAsync` ignores a snapshot whose `AggregateType` is not the name of the aggregate it loads, and logs a warning. A snapshot you save yourself must use `typeof(TAggregate).Name`.
- **Unknown event types on load** are skipped and logged as a warning. The aggregate then loads without that event; check the log after an event type is renamed or removed.
- **`SaveSnapshotAsync`** replaces the stored snapshot for the snapshot's own `TenantId` and `AggregateId`, not the ambient tenant. It throws `InvalidOperationException` when the stored snapshot is at a higher version. A snapshot older than the archived boundary still makes loads miss the events between its version and the boundary, so call it outside the archiver only when you hold the authoritative state.
- **Archive runs are not locked.** Two runs at the same time collide on the database (unique index, primary key, or concurrency) and the loser logs errors. Run one archive job per database.
- **Cancellation.** `ArchiveOldEventsAsync` throws `OperationCanceledException` when it is cancelled. Other failures on one stream are counted in `Errors` and the run continues with the next stream.
- **S3 bucket creation.** The S3 provider requests the tenant bucket once per storage instance. When the credentials may not create buckets (`AccessDenied`), it assumes the bucket is provisioned and lets the object write report a missing bucket. Not verified against a live service.

## Checklist

- `ITenantService` is registered and sets the tenant for each request or job.
- The provider and its options are configured in the options action, not in the library.
- Every aggregate that is archived overrides `GetSnapshotData` and `RestoreState`.
- Every event and snapshot type is declared on the `JsonSerializerContext`.
- Command handlers catch `DbUpdateException` and `InvalidOperationException`, reload the aggregate and retry; one archive job runs per database.
