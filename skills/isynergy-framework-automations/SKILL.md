---
name: isynergy-framework-automations
description: "I-Synergy Framework: Use when a project defines rule-based automations with ISynergy.Framework.Automations (package I-Synergy.Framework.Automations) - an Automation with conditions and actions, executed against a value, and queued or scheduled actions run by background services. Typical requests - register automation services, implement IAutomationManager or IActionManager, define an automation with Condition<T>, CommandAction, DelayAction or RepeatPreviousAction, run an automation through IAutomationService, or configure AutomationOptions. Key type names - Automation, Condition<TEntity>, CommandAction, DelayAction, ScheduledAction, RepeatPreviousAction<TEntity>, IAutomationService, IAutomationManager, IActionManager, ActionResult, AutomationOptions."
---

# Automations

## Package

- `I-Synergy.Framework.Automations` (NuGet id). It depends on `I-Synergy.Framework.Core`, which brings the hosting packages.
- Targets net10.0 and net11.0.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`, for example `2026.11207.11459`). Unreleased changes for this package: `IActionService` and `IAutomationService` methods take a `CancellationToken`; the `prefix` of `AddAutomationServices` is joined with a `:` separator (breaking for a non-empty prefix); `AutomationService.ExecuteAsync` returns `Succeeded = false` for a failed run. Check the installed package's signatures before calling them.

## Two parts

1. **Automation execution.** `IAutomationService.ExecuteAsync(automation, value, cancellationTokenSource)` checks the automation's conditions against `value`. If the automation is active and the conditions hold, it builds a queue from the actions and runs them in order. It returns `ActionResult` (`Succeeded`, `Result`).
2. **Queued actions.** `DelayAction`, `ScheduledAction` and `RepeatPreviousAction` belong to the action queue. Two hosted services, `ActionQueuingBackgroundService` and `AutomationBackgroundService`, read it through `IActionService`. Their timing and failure handling are described in "Behavior that surprises".

## Register

Usings for the snippets below:

<!-- example: automations.usings -->
```csharp
using ISynergy.Framework.Automations;
using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.Actions;
using ISynergy.Framework.Automations.Conditions;
using ISynergy.Framework.Automations.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
```

`AddAutomationServices` registers the services, the executors and the two hosted services. It does not register the stores. The application must register `IAutomationManager` and `IActionManager`, or the hosted services fail to start.

<!-- example: automations.registration -->
```csharp
services.AddSingleton<IAutomationManager, InMemoryAutomationManager>();
services.AddSingleton<IActionManager, InMemoryActionManager>();
services.AddAutomationServices(configuration);
```

`AddAutomationServices` is annotated `RequiresDynamicCode` and `RequiresUnreferencedCode`, because the options are bound by reflection.

Options are read from the `AutomationOptions` section:

```json
{
  "AutomationOptions": {
    "DefaultQueueRefreshRate": "00:00:10"
  }
}
```

- Only `DefaultQueueRefreshRate` has an effect. It is the interval at which the queue is rebuilt.
- `DefaultTimeout` is never read. `DefaultRefreshRate` sets the periodic refresh of automations (see below).
- The `prefix` argument is joined with `:` unless it already ends with `:`. `"MyApp"` and `"MyApp:"` both bind `MyApp:AutomationOptions`.
- The `configuration` argument is not used. The options bind to the `IConfiguration` registered in the container.

## Store

`IAutomationManager` (`GetItemAsync`, `AddAsync`, `RemoveAsync`, `UpdateAsync`, `GetItemsAsync`) and `IActionManager` (`GetItemAsync`, `AddAsync`, `RemoveAsync`, `UpdateAsync`, `GetFirstUpcomingTaskAsync`, `GetItemsAsync(bool onlyActive = true)`, `SetActionExcecutedAsync`, `GetTimePreviousCompletedTaskAsync`) are the application's storage. The in-memory examples below show their shape.

## Define an automation

An automation has a name, an active flag, an execution timeout, conditions and actions. Each condition is generic over the value type it checks; a value of another type fails the condition. The reference class is `Automation` in namespace `ISynergy.Framework.Automations`.

<!-- example: automations.define -->
```csharp
var automation = new Automation
{
    Name = "Overheat alert",
    IsActive = true,
    ExecutionTimeout = TimeSpan.FromSeconds(10),
};

automation.Conditions.Add(new Condition<SensorReading>(automation.AutomationId, reading => reading.Temperature > 80));
automation.Actions.Add(new CommandAction(automation.AutomationId, new AlertCommand(), "overheat"));
return automation;
```

`CommandAction` runs an `System.Windows.Input.ICommand` with a parameter. The executor checks `CanExecute` when the queue is built, not when it runs.

## Execute

<!-- example: automations.execute -->
```csharp
using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
ActionResult result = await automationService.ExecuteAsync(automation, reading, timeout);
return result.Succeeded;
```

`ValidateConditionsAsync(automation, value)` evaluates only the conditions. `ExecuteAsync` returns `Succeeded = false` when the automation is inactive or the conditions fail.

## Behavior that surprises

- **Conditions combine from left to right.** The first condition's own result starts the evaluation; its operator has nothing to combine with. An automation with no conditions runs when it is active.
- **A queued action that throws is not marked executed.** `ActionService` rethrows the failure, and `ActionQueuingBackgroundService` logs it. The action stays pending, so the next queue refresh runs it again, and a failing action repeats at each refresh. Make queued actions idempotent, or remove a failing action from the store.
- **Triggers do not fire.** `ITrigger` types are data. Nothing in the package subscribes to or evaluates them. The constructors of `BaseNumericTrigger` and `BaseTrigger<T>` discard the function and the callback. Your code must call `ExecuteAsync` itself.
- **`EventTrigger<T>` never unsubscribes** from the event it attaches to, so the event keeps the entity and the trigger alive.
- **A `DelayAction` with no previous completed action is never scheduled.** Its start time is unknown, so the queue waits on it and the actions behind it do not run.
- **Repeat conditions are evaluated once, when the queue is built**, against the same `value`. A condition that depends on an earlier action's effect never changes, so the loop runs to `countCircuitBreaker` (default 100) or stops at once.
- **Timeouts throw; failures do not.** When the timeout cancels the run, `ExecuteAsync` throws `OperationCanceledException`. A failed action is logged and `ExecuteAsync` returns `Succeeded = false`.
- **A nested automation that runs itself stops at the cycle.** `ExecuteAsync` logs a warning and returns `Succeeded = false` for the nested run.
- **`CommandAction` runs `Execute` on a thread-pool thread** (`Task.Run`). A command that touches UI-bound state must marshal to the UI thread itself. `CanExecute` is checked again just before `Execute`.
- **Unused settings.** `AutomationOptions.DefaultTimeout`, `Automation.Mode` (`RunModes`), and `Timeout` on `ScheduledAction` and `CommandAction` are never read. Only `ExecutionTimeout` on the automation applies.
- **Automations are refreshed periodically** only when `AutomationOptions.DefaultRefreshRate` is greater than zero. Otherwise they load once at start, and you must call `RefreshAutomationsAsync` after you change one.

## Checklist

- Stores are registered before `AddAutomationServices`, and `IAutomationManager` and `IActionManager` are registered by the application.
- The first condition of an automation is the one whose result starts the evaluation.
- `ExecuteAsync` callers check `Succeeded`, and catch `OperationCanceledException` for a timeout.
- No automation runs another that can reach it again (the cycle is stopped, but the run is skipped).
- Queued actions are safe to run again after a failure.
