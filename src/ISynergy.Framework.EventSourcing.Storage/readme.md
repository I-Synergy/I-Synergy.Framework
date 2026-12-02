# I-Synergy Framework EventSourcing Storage

Provider-agnostic cold-tier archiving abstractions and services for I-Synergy Event Sourcing.

## Included types

- `IEventArchiver` — runs the archive job (snapshot + upload + delete hot events)
- `IEventArchiveReader` — reads full history from cold + hot storage
- `IEventArchiveStorage` — provider-agnostic storage back-end interface
- `EventArchiveSettings` — configuration bound from `EventArchive` section
- `EventArchiver` — default `IEventArchiver` implementation
- `EventArchiveReader` — default `IEventArchiveReader` implementation

## Usage

Register a storage back-end (e.g. `AddAzureEventArchiveStorage()` from the Azure package), then:

```csharp
services.AddEventArchiving(configuration);
```

Inject `IEventArchiver` to run the job, `IEventArchiveReader` for audit queries.

## Trimming and Native AOT

This package is built on EF Core (through `ISynergy.Framework.EventSourcing.EntityFramework`), which is **not** trim
or Native AOT compatible, so it does not declare `IsAotCompatible`. Applications that use it should publish with
ReadyToRun (or plain JIT) and without trimming.

Within that limit, `AddEventArchiving(configuration)` finds aggregate types by scanning the loaded assemblies and is
annotated `RequiresUnreferencedCode`. `AddEventArchiving(configuration, aggregateFactories)` takes an explicit map of
aggregate type name to factory (`DictionaryAggregateFactory`) and does no assembly scan.
