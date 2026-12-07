---
name: isynergy-framework-cqrs
description: "I-Synergy Framework: Use when a project separates commands and queries with ISynergy.Framework.CQRS (package I-Synergy.Framework.CQRS). Typical requests - register command and query handlers, dispatch a command or query through ICommandDispatcher or IQueryDispatcher, write an ICommandHandler or IQueryHandler, add command notifications or handler logging, or fix a dispatch error. Key type names - ICommand, ICommand<TResult>, ICommandHandler<TCommand>, ICommandHandler<TCommand, TResult>, IQuery<TResult>, IQueryHandler<TQuery, TResult>, ICommandDispatcher, IQueryDispatcher, QueryDispatchTable."
---

# CQRS

## Package

- `I-Synergy.Framework.CQRS` (NuGet id). It depends on `I-Synergy.Framework.Core`, which brings the Microsoft.Extensions hosting and DI packages.
- Targets net10.0 and net11.0.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`, for example `2026.11207.11459`). The CHANGELOG `Unreleased` section has no breaking change for this package. Its only change is additive: `ICommand<TResult>` and `IQuery<TResult>` carry a default interface member `ResultType`. Existing commands and queries compile unchanged.

Older CHANGELOG entries and the package readme mention a query dispatch registration and a handler source generator. Neither is in this package's source; register the pieces as shown below.

## Types and namespaces

- `ICommand` and `ICommand<TResult>`: namespace `ISynergy.Framework.CQRS.Commands`. A marker interface; a command with a result implements `ICommand<TResult>`.
- `ICommandHandler<TCommand>`: namespace `ISynergy.Framework.CQRS.Commands`. `Task HandleAsync(TCommand command, CancellationToken cancellationToken = default)`.
- `ICommandHandler<TCommand, TResult>`: namespace `ISynergy.Framework.CQRS.Abstractions.Commands`. `Task<TResult> HandleAsync(...)`.
- `IQuery<TResult>` and `IQueryHandler<TQuery, TResult>`: namespace `ISynergy.Framework.CQRS.Queries`.
- `ICommandDispatcher` and `IQueryDispatcher`: namespace `ISynergy.Framework.CQRS.Abstractions.Dispatchers`. Both are registered scoped by `AddCQRS()`.
- `QueryDispatchTable`: namespace `ISynergy.Framework.CQRS.Dispatch`.

Commands carry individual parameters, and records are the usual shape.

## Register

Usings for the snippets below:

<!-- example: cqrs.usings -->
```csharp
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.CQRS.Abstractions.Commands;
using ISynergy.Framework.CQRS.Abstractions.Dispatchers;
using ISynergy.Framework.CQRS.Commands;
using ISynergy.Framework.CQRS.Extensions;
using ISynergy.Framework.CQRS.Queries;
using Microsoft.Extensions.DependencyInjection;
```

`AddCQRS()` registers `ICommandDispatcher` and `IQueryDispatcher`. `AddHandlers(params Assembly[])` finds every exported type that implements a handler interface and registers it scoped under each such interface.

<!-- example: cqrs.registration -->
```csharp
services.AddCQRS();
services.AddHandlers(typeof(CreateOrderCommandHandler).Assembly);
```

`AddHandlers` scans assemblies at run time. It is annotated `RequiresUnreferencedCode`, so it is not trim-safe or Native AOT-safe. For those, register each handler by hand (see "Native AOT and manual registration"). The decorators below are annotated `RequiresUnreferencedCode`, and `AddCQRSLogging` also `RequiresDynamicCode`.

The decorators are optional and must be added after the handlers they wrap; they only decorate registrations that exist when they are called:

<!-- example: cqrs.decorators -->
```csharp
services.AddScoped<IMessengerService, MessengerService>();
services.AddCommandNotifications();
services.AddCQRSLogging();
```

- `AddCommandNotifications()` sends a `CommandMessage` through `IMessengerService` after each successful command, with and without a result. It needs an `IMessengerService` registration. The reference `MessengerService` needs `ILogger<MessengerService>`.
- `AddCQRSLogging()` logs debug entries around each handler and an error entry on failure. It decorates only commands without a result (`ICommandHandler<TCommand>`); commands with a result are not logged.

## Write handlers

Commands and queries are records; handlers take the individual values they need from them and return what the caller needs. A handler for a command that produces a result implements the two-argument interface.

<!-- example: cqrs.command -->
```csharp
public sealed record CreateOrderCommand(string CustomerId, decimal Amount) : ICommand<int>;
```

<!-- example: cqrs.command-handler -->
```csharp
public sealed class CreateOrderCommandHandler(IOrderStore orders) : ICommandHandler<CreateOrderCommand, int>
{
    public Task<int> HandleAsync(CreateOrderCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return orders.AddAsync(command.CustomerId, command.Amount, cancellationToken);
    }
}
```

A command without a result implements `ICommand` and `ICommandHandler<TCommand>`:

<!-- example: cqrs.void-command -->
```csharp
public sealed record CancelOrderCommand(int OrderId) : ICommand;
```

<!-- example: cqrs.void-command-handler -->
```csharp
public sealed class CancelOrderCommandHandler(IOrderStore orders) : ICommandHandler<CancelOrderCommand>
{
    public Task HandleAsync(CancelOrderCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return orders.CancelAsync(command.OrderId, cancellationToken);
    }
}
```

A query returns a result, and its handler implements `IQueryHandler`. The result type here is nullable, so a missing order is `null`:

<!-- example: cqrs.query -->
```csharp
public sealed record GetOrderByIdQuery(int OrderId) : IQuery<OrderResponse?>;
```

<!-- example: cqrs.query-handler -->
```csharp
public sealed class GetOrderByIdQueryHandler(IOrderStore orders) : IQueryHandler<GetOrderByIdQuery, OrderResponse?>
{
    public Task<OrderResponse?> HandleAsync(GetOrderByIdQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return orders.FindAsync(query.OrderId, cancellationToken);
    }
}
```

## Dispatch

Always pass the type arguments of the typed overloads explicitly, as below.

<!-- example: cqrs.dispatch-command -->
```csharp
int orderId = await commands.DispatchAsync<CreateOrderCommand, int>(new CreateOrderCommand("C-100", 49.90m), cancellationToken);
await commands.DispatchAsync(new CancelOrderCommand(orderId), cancellationToken);
```

<!-- example: cqrs.dispatch-query -->
```csharp
OrderResponse? order = await queries.DispatchAsync<GetOrderByIdQuery, OrderResponse?>(new GetOrderByIdQuery(orderId), cancellationToken);
```

Behavior to work around:

- `DispatchAsync(command)` with a variable typed as `ICommand<T>` binds to the overload without a result. The result type cannot be inferred, so the call compiles and then fails at run time, because no `ICommandHandler<TCommand>` is registered. Always write `DispatchAsync<TCommand, TResult>`.
- The untyped `IQueryDispatcher.DispatchAsync<TResult>(IQuery<TResult>)` is annotated `RequiresDynamicCode` and `RequiresUnreferencedCode`. Use the typed overload.
- `QueryDispatchTable` is read only by that untyped overload. The typed overload resolves the handler from DI and ignores the table.
- The dispatchers log a failure and rethrow it. The command dispatcher also logs a cancellation as an error; the query dispatcher does not.

## Native AOT and manual registration

For trimmed or Native AOT publishing, skip `AddHandlers`, `AddCommandNotifications` and `AddCQRSLogging`, and register the closed handler types yourself:

<!-- example: cqrs.manual-registration -->
```csharp
services.AddScoped<ICommandHandler<CreateOrderCommand, int>, CreateOrderCommandHandler>();
services.AddScoped<ICommandHandler<CancelOrderCommand>, CancelOrderCommandHandler>();
services.AddScoped<IQueryHandler<GetOrderByIdQuery, OrderResponse?>, GetOrderByIdQueryHandler>();
```

## Behavior that surprises

- Decorators run only on registrations present when they are called. Calling `AddCQRSLogging()` or `AddCommandNotifications()` twice, or registering one command's handler twice, wraps the handler again: each command is logged or notified once per wrapper. Call each once, after all handlers.
- The decorators create the inner handler with `ActivatorUtilities`, outside the container. The container does not dispose it, so a handler that implements `IDisposable` or `IAsyncDisposable` is not disposed.
- The notification decorator publishes only after the handler returns. If the handler throws, no message is sent.
- Handler lookup uses the closed interface. A handler registered for `ICommandHandler<TCommand>` is not found for `ICommandHandler<TCommand, TResult>`, and the reverse.
- The CHANGELOG and the package readme show older namespaces and an older query registration. Use the namespaces in this skill.

## Checklist

- Each command or query type is in its own file, with one handler per type.
- Every handler is registered before the decorators are added.
- Typed dispatch calls pass both type arguments.
- For Native AOT, handlers are registered manually and the untyped query overload is not used.
