# I-Synergy Framework EventSourcing Storage

Provider-agnostic cold-tier archiving abstractions and services for I-Synergy Event Sourcing.

## Included types

- `IEventArchiver` — runs the archive job (snapshot + upload + delete hot events)
- `IEventArchiveReader` — reads full history from cold + hot storage
- `IEventArchiveStorage` — provider-agnostic storage back-end interface
- `IAggregateFactory` — creates an aggregate from the aggregate name stored with its events
- `DictionaryAggregateFactory` — `IAggregateFactory` over an explicit map; `Register<TAggregate>` adds an aggregate to the map
- `EventArchiveSettings` — configuration bound from `EventArchive` section
- `EventArchiver` — default `IEventArchiver` implementation
- `EventArchiveReader` — default `IEventArchiveReader` implementation

## Usage

Register a storage back-end (e.g. `AddAzureEventArchiveStorage()` from the Azure package), then register the aggregates
the archiver must snapshot:

```csharp
var aggregateFactories = new Dictionary<string, Func<AggregateRoot<Guid>>>();
DictionaryAggregateFactory.Register<OrderAggregate>(aggregateFactories);

services.AddEventArchiving(configuration, aggregateFactories);
```

`Register<TAggregate>` creates the aggregate with `new TAggregate()`, requires a parameterless constructor, and registers
the full name and the short name (the name `AggregateRepository` stores). Pass a name to use a different key. A
registration whose key is already taken throws, and the map is left unchanged.

A stream whose aggregate is not in the map is not snapshotted, so it is not archived, and a warning is logged.

Inject `IEventArchiver` to run the job, `IEventArchiveReader` for audit queries.

## Trimming and Native AOT

This package is built on EF Core (through `ISynergy.Framework.EventSourcing.EntityFramework`), which is **not** trim
or Native AOT compatible, so it does not declare `IsAotCompatible`. Applications that use it should publish with
ReadyToRun (or plain JIT) and without trimming.

The package performs no assembly scan. Aggregates are registered explicitly with `DictionaryAggregateFactory.Register`,
so the aggregate lookup is reflection-free.
