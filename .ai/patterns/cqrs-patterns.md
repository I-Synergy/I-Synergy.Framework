# CQRS Implementation Patterns

Complete patterns for implementing Command Query Responsibility Segregation.

## Core Concepts

### CQRS Separation

- **Commands** - Change system state (Create, Update, Delete)
- **Queries** - Read data without side effects (Get, List, Search)
- **Handlers** - Execute commands/queries
- **Responses** - Return data from handlers (wrap Models)

### Key Principles

1. Commands use **individual primitive parameters** (NOT model objects, NOT entities)
2. Queries use **named parameters** for optional filters
3. Handlers inject **DataContext directly** (NO repository layer)
4. **Never expose** domain entities in public APIs — not as parameters, not as return values
5. One handler per command/query (Single Responsibility)
6. **Data access** uses named DbSet properties on DataContext for **all** operations: `dataContext.{Entities}.FirstOrDefaultAsync`, `.Add`, `.Remove`, `SaveChangesAsync` — **never call `.Update()` on tracked entities** (change tracker handles property mutations automatically)
7. Entities are used **internally** for domain logic and persistence — never passed across layer boundaries
8. Each operation gets its own **subfolder** with separate files for Command/Query, Handler, and Response
9. Handler classes are named with `CommandHandler` / `QueryHandler` suffix

### Framework Namespaces

| Interface | Namespace |
|-|-|
| `ICommand<TResponse>` | `ISynergy.Framework.CQRS.Commands` |
| `ICommandHandler<TCommand, TResponse>` | `ISynergy.Framework.CQRS.Abstractions.Commands` |
| `IQuery<TResponse>` | `ISynergy.Framework.CQRS.Queries` |
| `IQueryHandler<TQuery, TResponse>` | `ISynergy.Framework.CQRS.Queries` |

---

## File Organization

Each operation gets its own subfolder with three separate files:

```
src/I-Synergy.Framework.Domain.{Domain}/
  Features/{Entity}/
    Commands/
      Create{Entity}/
        Create{Entity}Command.cs
        Create{Entity}CommandHandler.cs
        Create{Entity}Response.cs
      Update{Entity}/
        Update{Entity}Command.cs
        Update{Entity}CommandHandler.cs
        Update{Entity}Response.cs
      Delete{Entity}/
        Delete{Entity}Command.cs
        Delete{Entity}CommandHandler.cs
        Delete{Entity}Response.cs
    Queries/
      Get{Entity}ById/
        Get{Entity}ByIdQuery.cs
        Get{Entity}ByIdQueryHandler.cs
        Get{Entity}ByIdResponse.cs
      Get{Entities}List/
        Get{Entities}ListQuery.cs
        Get{Entities}ListQueryHandler.cs
        Get{Entities}ListResponse.cs
  Models/
    {Entity}.cs                    (positional record)
  Extensions/
    ServiceCollectionExtensions.cs
```

---

## Command Patterns

### Create Command

```csharp
// File: Create{Entity}Command.cs
using ISynergy.Framework.CQRS.Commands;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Commands.Create{Entity};

public sealed record Create{Entity}Command(
    Guid OwnerId,
    string Description,
    DateTimeOffset StartingDate,
    DateTimeOffset EndingDate) : ICommand<Create{Entity}Response>;
```

```csharp
// File: Create{Entity}Response.cs
namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Commands.Create{Entity};

public sealed record Create{Entity}Response(Guid {Entity}Id);
```

### Update Command

```csharp
// File: Update{Entity}Command.cs
using ISynergy.Framework.CQRS.Commands;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Commands.Update{Entity};

public sealed record Update{Entity}Command(
    Guid {Entity}Id,
    Guid OwnerId,
    string Description,
    DateTimeOffset StartingDate,
    DateTimeOffset EndingDate) : ICommand<Update{Entity}Response>;
```

```csharp
// File: Update{Entity}Response.cs
namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Commands.Update{Entity};

public sealed record Update{Entity}Response(bool Success);
```

### Delete Command

```csharp
// File: Delete{Entity}Command.cs
using ISynergy.Framework.CQRS.Commands;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Commands.Delete{Entity};

public sealed record Delete{Entity}Command(Guid {Entity}Id, Guid OwnerId) : ICommand<Delete{Entity}Response>;
```

```csharp
// File: Delete{Entity}Response.cs
namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Commands.Delete{Entity};

public sealed record Delete{Entity}Response(bool Success);
```

---

## Query Patterns

### Get By ID Query

```csharp
// File: Get{Entity}ByIdQuery.cs
using ISynergy.Framework.CQRS.Queries;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Queries.Get{Entity}ById;

public sealed record Get{Entity}ByIdQuery(Guid {Entity}Id, Guid OwnerId) : IQuery<Get{Entity}ByIdResponse>;
```

```csharp
// File: Get{Entity}ByIdResponse.cs
using I-Synergy.Framework.Domain.{Domain}.Models;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Queries.Get{Entity}ById;

public sealed record Get{Entity}ByIdResponse({Entity}? {Entity});
```

### Get List Query

```csharp
// File: Get{Entities}ListQuery.cs
using ISynergy.Framework.CQRS.Queries;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Queries.Get{Entities}List;

public sealed record Get{Entities}ListQuery(Guid OwnerId) : IQuery<Get{Entities}ListResponse>;
```

```csharp
// File: Get{Entities}ListResponse.cs
using I-Synergy.Framework.Domain.{Domain}.Models;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Queries.Get{Entities}List;

public sealed record Get{Entities}ListResponse(IReadOnlyList<{Entity}> {Entities});
```

### Query with Optional Filters

```csharp
public sealed record GetDepositsTotalAmountQuery(
    Guid OwnerId,
    Guid? GoalId = null,
    Guid? BudgetId = null,
    DateTimeOffset? StartDate = null,
    DateTimeOffset? EndDate = null
) : IQuery<decimal>;

// Usage with named parameters
var query = new GetDepositsTotalAmountQuery(OwnerId: ownerId, GoalId: id);
var query = new GetDepositsTotalAmountQuery(OwnerId: ownerId, BudgetId: id);
var query = new GetDepositsTotalAmountQuery(OwnerId: ownerId, StartDate: start, EndDate: end);
```

---

## Owner Scoping

Authentication proves who the caller is, not which rows they may touch. Every operation on owned data is scoped to the caller's owner: the tenant or, for a per-user resource, the user id.

- **The owner is an individual parameter** (`Guid OwnerId`) on every command and query. The endpoint sets it from the validated token (`CallerOwnerId(user)`, see `.ai/reference/templates/endpoint.cs.txt`). It is never read from the body, the query string or the route.
- **The filter is part of the lookup**, not a check after the row is loaded.
- **A foreign row answers as a missing row:** null from a query, 404 from a route for a command. The caller cannot tell the two apart, so identifiers cannot be probed.
- **Every route group requires authentication** (`RequireAuthorization()`).

```csharp
var entity = await dataContext.{Entities}.FirstOrDefaultAsync(
    e => e.{Entity}Id == command.{Entity}Id && e.OwnerId == command.OwnerId,
    cancellationToken);
```

---

## Handler Patterns

### Create Handler

```csharp
// File: Create{Entity}CommandHandler.cs
using ISynergy.Data;
using ISynergy.Framework.CQRS.Abstractions.Commands;
using Microsoft.Extensions.Logging;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Commands.Create{Entity};

public sealed class Create{Entity}CommandHandler(
    DataContext dataContext,
    ILogger<Create{Entity}CommandHandler> logger)
    : ICommandHandler<Create{Entity}Command, Create{Entity}Response>
{
    public async Task<Create{Entity}Response> HandleAsync(
        Create{Entity}Command command,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Creating {entity} with description {Description}", command.Description);

        var entity = new Entities.{Domain}.{Entity}
        {
            {Entity}Id = Guid.NewGuid(),
            OwnerId = command.OwnerId,
            Description = command.Description,
            StartingDate = command.StartingDate,
            EndingDate = command.EndingDate
        };

        dataContext.{Entities}.Add(entity);
        var rowsAffected = await dataContext.SaveChangesAsync(cancellationToken);

        if (rowsAffected > 0)
        {
            logger.LogInformation("Successfully created {entity} {Id}", entity.{Entity}Id);
            return new Create{Entity}Response(entity.{Entity}Id);
        }

        logger.LogWarning("Failed to create {entity} - no rows affected");
        throw new InvalidOperationException("Failed to create {entity}");
    }
}
```

### Update Handler

```csharp
// File: Update{Entity}CommandHandler.cs
using ISynergy.Data;
using ISynergy.Framework.CQRS.Abstractions.Commands;
using Microsoft.Extensions.Logging;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Commands.Update{Entity};

public sealed class Update{Entity}CommandHandler(
    DataContext dataContext,
    ILogger<Update{Entity}CommandHandler> logger)
    : ICommandHandler<Update{Entity}Command, Update{Entity}Response>
{
    public async Task<Update{Entity}Response> HandleAsync(
        Update{Entity}Command command,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Updating {entity} {Id}", command.{Entity}Id);

        var entity = await dataContext.{Entities}.FirstOrDefaultAsync(
            e => e.{Entity}Id == command.{Entity}Id && e.OwnerId == command.OwnerId,
            cancellationToken);

        if (entity is null)
        {
            logger.LogWarning("{Entity} {Id} not found", command.{Entity}Id);
            throw new InvalidOperationException("{Entity} " + command.{Entity}Id + " not found");
        }

        entity.Description = command.Description;
        entity.StartingDate = command.StartingDate;
        entity.EndingDate = command.EndingDate;

        // Zero rows on an unchanged entity is success, so the row count is not checked
        await dataContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Successfully updated {entity} {Id}", command.{Entity}Id);
        return new Update{Entity}Response(true);
    }
}
```

### Delete Handler

```csharp
// File: Delete{Entity}CommandHandler.cs
using ISynergy.Data;
using ISynergy.Framework.CQRS.Abstractions.Commands;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Commands.Delete{Entity};

public sealed class Delete{Entity}CommandHandler(
    DataContext dataContext,
    ILogger<Delete{Entity}CommandHandler> logger)
    : ICommandHandler<Delete{Entity}Command, Delete{Entity}Response>
{
    public async Task<Delete{Entity}Response> HandleAsync(
        Delete{Entity}Command command,
        CancellationToken cancellationToken = default)
    {
        var entity = await dataContext.{Entities}.FirstOrDefaultAsync(
            e => e.{Entity}Id == command.{Entity}Id && e.OwnerId == command.OwnerId,
            cancellationToken);

        if (entity is null)
        {
            logger.LogWarning("{Entity} {Id} not found", command.{Entity}Id);
            throw new InvalidOperationException($"{{Entity}} {command.{Entity}Id} not found");
        }

        dataContext.{Entities}.Remove(entity);
        var rowsAffected = await dataContext.SaveChangesAsync(cancellationToken);

        if (rowsAffected > 0)
        {
            logger.LogInformation("Successfully deleted {entity} {Id}", command.{Entity}Id);
            return new Delete{Entity}Response(true);
        }

        logger.LogWarning("Failed to delete {entity} {Id} - no rows affected", command.{Entity}Id);
        throw new InvalidOperationException($"Failed to delete {{Entity}} {command.{Entity}Id}");
    }
}
```

### Get By ID Handler

```csharp
// File: Get{Entity}ByIdQueryHandler.cs
using ISynergy.Data;
using I-Synergy.Framework.Domain.{Domain}.Models;
using ISynergy.Framework.CQRS.Queries;
using Microsoft.Extensions.Logging;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Queries.Get{Entity}ById;

public sealed class Get{Entity}ByIdQueryHandler(
    DataContext dataContext,
    ILogger<Get{Entity}ByIdQueryHandler> logger)
    : IQueryHandler<Get{Entity}ByIdQuery, Get{Entity}ByIdResponse>
{
    public async Task<Get{Entity}ByIdResponse> HandleAsync(
        Get{Entity}ByIdQuery query,
        CancellationToken cancellationToken = default)
    {
        try
        {
            logger.LogDebug("Retrieving {entity} {Id}", query.{Entity}Id);

            var entity = await dataContext.{Entities}.FirstOrDefaultAsync(
                e => e.{Entity}Id == query.{Entity}Id && e.OwnerId == query.OwnerId,
                cancellationToken);
            // TODO: map entity to {Entity} model
            var model = /* map entity */;

            if (model is null)
            {
                logger.LogDebug("{Entity} {Id} not found", query.{Entity}Id);
            }

            return new Get{Entity}ByIdResponse(model);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error retrieving {entity} {Id}", query.{Entity}Id);
            throw new InvalidOperationException($"An unexpected error occurred while retrieving the {{Entity}}");
        }
    }
}
```

### Get List Handler

```csharp
// File: Get{Entities}ListQueryHandler.cs
using ISynergy.Data;
using I-Synergy.Framework.Domain.{Domain}.Models;
using ISynergy.Framework.CQRS.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace I-Synergy.Framework.Domain.{Domain}.Features.{Entity}.Queries.Get{Entities}List;

public sealed class Get{Entities}ListQueryHandler(
    DataContext dataContext,
    ILogger<Get{Entities}ListQueryHandler> logger)
    : IQueryHandler<Get{Entities}ListQuery, Get{Entities}ListResponse>
{
    public async Task<Get{Entities}ListResponse> HandleAsync(
        Get{Entities}ListQuery query,
        CancellationToken cancellationToken = default)
    {
        logger.LogDebug("Retrieving all {entities}");

        var models = await dataContext.{Entities}
            .Where(e => e.OwnerId == query.OwnerId)
            .OrderBy(e => e.Description)
            .Select(e => /* map e to {Entity} model */)
            .ToListAsync(cancellationToken);

        logger.LogDebug("Retrieved {Count} {entities}", models.Count);

        return new Get{Entities}ListResponse(models);
    }
}
```

### Complex Query with Filters

```csharp
public async Task<Get{Entities}ByFilterResponse> HandleAsync(
    Get{Entities}ByFilterQuery query,
    CancellationToken cancellationToken = default)
{
    var queryable = dataContext.{Entities}
        .Include(e => e.RelatedEntities) // Prevent N+1
        .Where(e => e.OwnerId == query.OwnerId);

    if (query.Filter1Id.HasValue)
        queryable = queryable.Where(e => e.Filter1Id == query.Filter1Id.Value);

    if (query.StartDate.HasValue)
        queryable = queryable.Where(e => e.CreatedDate >= query.StartDate.Value);

    if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        queryable = queryable.Where(e => e.Description.Contains(query.SearchTerm));

    var models = await queryable
        .OrderBy(e => e.Description)
        .Select(e => /* map e to {Entity} model */)
        .ToListAsync(cancellationToken);

    return new Get{Entities}ByFilterResponse(models);
}
```

---

## Model Pattern

Models are positional records in the domain project's `Models/` folder.

```csharp
// File: I-Synergy.Framework.Domain.{Domain}/Models/{Entity}.cs
namespace I-Synergy.Framework.Domain.{Domain}.Models;

/// <summary>
/// Represents a {entity}.
/// </summary>
public sealed record {Entity}(
    Guid {Entity}Id,
    string Description,
    DateTimeOffset StartingDate,
    DateTimeOffset EndingDate);
```

Key rules:
- No "Model" suffix (just `Budget`, not `BudgetModel`)
- Positional record syntax
- Lives in `I-Synergy.Framework.Domain.{Domain}.Models` namespace (inside domain project, not separate project)

---

## Data Access Patterns

### EF Core Primitives (Correct)

```csharp
// Create — named DbSet Add, SaveChanges
var entity = new Entities.{Domain}.{Entity} { {Entity}Id = Guid.NewGuid(), OwnerId = command.OwnerId, ... };
dataContext.{Entities}.Add(entity);
var rowsAffected = await dataContext.SaveChangesAsync(cancellationToken);

// Read single — named DbSet FirstOrDefaultAsync, filtered on the owner, + map to model
var entity = await dataContext.{Entities}.FirstOrDefaultAsync(
    e => e.{Entity}Id == query.{Entity}Id && e.OwnerId == query.OwnerId,
    cancellationToken);
// TODO: map entity to {Entity} model
var model = /* map entity */;

// Read list — named DbSet, owner filter + Select projection
var models = await dataContext.{Entities}
    .Where(e => e.OwnerId == query.OwnerId)
    .OrderBy(e => e.Description)
    .Select(e => /* map e to {Entity} model */)
    .ToListAsync(cancellationToken);

// Update — FirstOrDefaultAsync + property mutation (no .Update() needed — change tracker handles it)
var entity = await dataContext.{Entities}.FirstOrDefaultAsync(
    e => e.{Entity}Id == command.{Entity}Id && e.OwnerId == command.OwnerId,
    cancellationToken);
entity.Description = command.Description;
await dataContext.SaveChangesAsync(cancellationToken);

// Delete — named DbSet FirstOrDefaultAsync, Remove, SaveChanges
var entity = await dataContext.{Entities}.FirstOrDefaultAsync(
    e => e.{Entity}Id == command.{Entity}Id && e.OwnerId == command.OwnerId,
    cancellationToken);
dataContext.{Entities}.Remove(entity);
await dataContext.SaveChangesAsync(cancellationToken);
```

### NOT Used (Wrong)

```csharp
// WRONG - Extension methods are NOT used in handlers
await dataContext.AddItemAsync<TEntity, TModel>(model, ct);
await dataContext.GetItemByIdAsync<TEntity, TModel, TKey>(id, ct);
await dataContext.UpdateItemAsync<TEntity, TModel>(model, ct);
await dataContext.RemoveItemAsync<TEntity, TKey>(id, ct);

// WRONG - Repositories are NOT used
await _repository.Add(model);
```

---

## Response Patterns

### When to Use Each Response Type

| Scenario | Response Type | Example |
|-|-|-|
| Create | Return ID only | `Create{Entity}Response(Guid {Entity}Id)` |
| Update | Return success | `Update{Entity}Response(bool Success)` |
| Delete | Return success | `Delete{Entity}Response(bool Success)` |
| Get by ID | Wrap nullable Model | `Get{Entity}ByIdResponse({Entity}? {Entity})` |
| List query | Wrap Model collection, scoped to the caller's owner | `Get{Entities}ListResponse(IReadOnlyList<{Entity}> {Entities})` |
| Aggregate | Return calculated value | `decimal` (total amount) |

---

## Service Registration

```csharp
// File: Extensions/ServiceCollectionExtensions.cs
using ISynergy.Framework.CQRS.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace I-Synergy.Framework.Domain.{Domain}.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection With{Domain}DomainHandlers(
        this IServiceCollection services)
    {
        var assembly = typeof(ServiceCollectionExtensions).Assembly;

        // Register CQRS handlers
        services.AddCQRS().AddHandlers(assembly);

        return services;
    }
}
```

---

## Event-Sourced Domains

Some domains layer event sourcing on top of the standard CQRS pattern. These domains have `Aggregates/` and `Events/` folders alongside `Features/` and use `IAggregateRepository<TAggregate, TKey>` from `ISynergy.Framework.EventSourcing`.

### Project Structure (event-sourced domain)

```
src/I-Synergy.Framework.Domain.{Domain}/
  Aggregates/
    {Entity}Aggregate.cs           (extends aggregate base, raises events)
  Events/
    {Entity}Events.cs              (domain event records)
  Features/{Entity}/
    Commands/Create{Entity}/
      Create{Entity}CommandHandler.cs   (uses both aggregate repo + EF read model)
    ...
```

### Command Handler Pattern (event-sourced)

```csharp
public sealed class Create{Entity}CommandHandler(
    DataContext dataContext,
    IAggregateRepository<{Entity}Aggregate, Guid> {entity}Repository,
    ILogger<Create{Entity}CommandHandler> logger)
    : ICommandHandler<Create{Entity}Command, Create{Entity}Response>
{
    public async Task<Create{Entity}Response> HandleAsync(
        Create{Entity}Command command,
        CancellationToken cancellationToken = default)
    {
        // 1. Create aggregate and apply domain method (raises domain event internally).
        var aggregate = new {Entity}Aggregate();
        aggregate.Create(Guid.NewGuid(), command.OwnerId, command.Prop1, command.Prop2);

        // 2. Append domain events to event store (append-only).
        await {entity}Repository.SaveAsync(aggregate, cancellationToken);

        // 3. Project aggregate state into EF Core read model.
        var entity = new Entities.{Domain}.{Entity}
        {
            {Entity}Id = aggregate.Id,
            OwnerId = aggregate.OwnerId,
            Prop1 = aggregate.Prop1,
            Prop2 = aggregate.Prop2
        };
        dataContext.{Entities}.Add(entity);
        await dataContext.SaveChangesAsync(cancellationToken);

        return new Create{Entity}Response(aggregate.Id);
    }
}
```

### Delete Handler Pattern (event-sourced)

```csharp
// 1. Load aggregate from event store (replays history). A foreign aggregate answers as a missing one.
var aggregate = await {entity}Repository.LoadAsync(command.{Entity}Id, cancellationToken);

if (aggregate is null || aggregate.OwnerId != command.OwnerId)
    throw new InvalidOperationException($"{Entity} {command.{Entity}Id} not found");

// 2. Apply delete method (raises domain event).
aggregate.Delete(DateTimeOffset.UtcNow);

// 3. Append event to event store.
await {entity}Repository.SaveAsync(aggregate, cancellationToken);

// 4. Remove from EF read model.
var entity = await dataContext.{Entities}.FirstOrDefaultAsync(
    e => e.{Entity}Id == command.{Entity}Id && e.OwnerId == command.OwnerId,
    cancellationToken);
if (entity is not null)
{
    dataContext.{Entities}.Remove(entity);
    await dataContext.SaveChangesAsync(cancellationToken);
}
```

### Key Rules for Event-Sourced Domains

- **Event store is append-only** — never update or delete event records.
- **Aggregate is the source of truth** — always load via `IAggregateRepository`, not from the EF read model.
- **EF read model is a projection** — it exists for query performance; it mirrors the aggregate state.
- **Query handlers** remain simple EF-only reads — they do NOT use the aggregate repository.
- **Domain services** (e.g., `BudgetSchedulingService`) may be injected alongside the aggregate repo for side effects.

---

## Common Pitfalls

### Wrong: Passing Model Objects to Commands

```csharp
// WRONG
public sealed record CreateDebtCommand(Debt Debt) : ICommand<CreateDebtResponse>;

// CORRECT
public sealed record CreateDebtCommand(
    Guid BudgetId,
    Guid OwnerId,
    string Description,
    decimal Amount
) : ICommand<CreateDebtResponse>;
```

### Wrong: Looking Up by Identifier Alone

```csharp
// WRONG - any signed-in caller can read or change another owner's row
var entity = await dataContext.{Entities}.FirstOrDefaultAsync(e => e.{Entity}Id == command.{Entity}Id, cancellationToken);

// CORRECT - the owner filter is part of the lookup, so a foreign row answers as a missing row
var entity = await dataContext.{Entities}.FirstOrDefaultAsync(
    e => e.{Entity}Id == command.{Entity}Id && e.OwnerId == command.OwnerId,
    cancellationToken);
```

### Wrong: Using Extension Methods for Data Access

```csharp
// WRONG
await dataContext.AddItemAsync<Budget, BudgetModel>(model, ct);
await dataContext.GetItemByIdAsync<Budget, BudgetModel, Guid>(id, ct);
await dataContext.RemoveItemAsync<Budget, Guid>(id, ct);

// CORRECT — use named DbSet properties
dataContext.Budgets.Add(entity);
await dataContext.Budgets.FirstOrDefaultAsync(e => e.BudgetId == id && e.OwnerId == ownerId, ct);
dataContext.Budgets.Remove(entity);
await dataContext.SaveChangesAsync(ct);
```

### Wrong: Flat DTOs as Responses

```csharp
// WRONG - Response with flat properties
public sealed record BudgetResponse(Guid BudgetId, string Description, ...);

// CORRECT - Response wraps Model
public sealed record GetBudgetByIdResponse(Budget? Budget);
public sealed record GetBudgetsListResponse(IReadOnlyList<Budget> Budgets);
```

### Wrong: Handler Naming Without Suffix

```csharp
// WRONG
public sealed class CreateBudgetHandler : ICommandHandler<...>
public sealed class GetBudgetByIdHandler : IQueryHandler<...>

// CORRECT
public sealed class CreateBudgetCommandHandler : ICommandHandler<...>
public sealed class GetBudgetByIdQueryHandler : IQueryHandler<...>
```

### Wrong: Exposing Domain Entities

```csharp
// WRONG - Returns domain entity
public async Task<Entities.Budgets.Budget> HandleAsync(...) { return entity; }

// CORRECT - Returns response wrapping model
public async Task<GetBudgetByIdResponse> HandleAsync(...)
{
    var entity = await dataContext.Budgets.FirstOrDefaultAsync(
        e => e.BudgetId == query.BudgetId && e.OwnerId == query.OwnerId, ct);
    // TODO: map entity to Budget model
    var budget = /* map entity */;
    return new GetBudgetByIdResponse(budget);
}
```
