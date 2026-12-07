---
name: isynergy-framework-automations
description: "I-Synergy Framework: Use when a project defines rule-based automations with ISynergy.Framework.Automations (package I-Synergy.Framework.Automations) - an Automation with conditions and actions, executed against a value, and queued or scheduled actions run by background services. Typical requests - register automation services, implement IAutomationManager or IActionManager, define an automation with Condition<T>, CommandAction, DelayAction or RepeatPreviousAction, run an automation through IAutomationService, or configure AutomationOptions. Key type names - Automation, Condition<TEntity>, CommandAction, DelayAction, ScheduledAction, RepeatPreviousAction<TEntity>, IAutomationService, IAutomationManager, IActionManager, ActionResult, AutomationOptions."
---

# Automations

## Package

- `I-Synergy.Framework.Automations` (NuGet id). It depends on `I-Synergy.Framework.Core`, which brings the hosting packages.
- Targets net10.0 and net11.0.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`, for example `2026.11207.11459`). Unreleased change for this package: `IActionService` and `IAutomationService` methods take a `CancellationToken`. Check the installed package's signatures before calling them.

## Two parts

1. **Automation execution.** `IAutomationService.ExecuteAsync(automation, value, cancellationTokenSource)` checks the automation's conditions against `value`. If the automation is active and the conditions hold, it builds a queue from the actions and runs them in order. It returns `ActionResult` (`Succeeded`, `Result`).
2. **Queued actions.** `DelayAction`, `ScheduledAction` and `RepeatPreviousAction` belong to the action queue. Two hosted services, `ActionQueuingBackgroundService` and `AutomationBackgroundService`, read it through `IActionService`. The queue behaves incorrectly (see "Behavior that surprises"); do not depend on queued actions until that is fixed.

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
- `DefaultTimeout` and `DefaultRefreshRate` are never read.
- The `prefix` argument is concatenated with `AutomationOptions` without a separator. Pass `"MyApp:"`, not `"MyApp"`, to bind `MyApp:AutomationOptions`.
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

- **Conditions combine from left to right, starting from `true`.** The first condition's operator is applied to `true`. If the first condition uses `OperatorTypes.Or`, the condition has no effect and the automation passes whatever its result. Start the list with an `And` condition.
- **Queued actions can run more than once.** On every queue refresh, `ActionQueuingBackgroundService` starts the next pending action immediately, not at its due time. A pending `DelayAction` or `ScheduledAction` can therefore start once per refresh interval, and each copy runs the action again. Do not rely on exactly-once execution.
- **Scheduled actions are mistimed.** `ActionExtensions.ToTask` computes the delay as `Now - ExecutionTime`, the wrong sign. A future `ScheduledAction` throws `ArgumentOutOfRangeException` when it starts, and an overdue one waits a second time for the time already elapsed.
- **Failed queued actions are marked executed.** `ActionService` checks `IsCompleted`, which is also true for a faulted task, then marks the action executed. Its failure is logged nowhere and not rethrown.
- **Triggers do not fire.** `ITrigger` types are data. Nothing in the package subscribes to or evaluates them. The constructors of `BaseNumericTrigger` and `BaseTrigger<T>` discard the function and the callback. Your code must call `ExecuteAsync` itself.
- **`EventTrigger<T>` never unsubscribes** from the event it attaches to, so the event keeps the entity and the trigger alive.
- **Automations are loaded once.** `AutomationBackgroundService` calls `RefreshAutomationsAsync` at start only. Call `IAutomationService.RefreshAutomationsAsync` after you add or change automations, or the service does not see them.
- **Nested automations have no cycle check.** An `AutomationAction` that runs an automation which (directly or through others) runs the first one recurses until the process fails.
- **Repeat conditions are evaluated once, when the queue is built**, against the same `value`. A condition that depends on an earlier action's effect never changes, so the loop runs to `countCircuitBreaker` (default 100) or stops at once. A repeat as the first action throws `ArgumentOutOfRangeException` while the queue is built.
- **Timeouts and failures are not reported as results.** When the timeout cancels the queue, `ExecuteAsync` throws `OperationCanceledException`. A failed action is logged as successful (`ContinueWith`) and the result stays `Succeeded = true`.
- **`CommandAction` runs `Execute` on a thread-pool thread** (`Task.Run`). A command that touches UI-bound state must marshal to the UI thread itself.
- **Executors are resolved from the root container.** The executor factory is a singleton, so its executors (registered scoped) come from the root provider. With scope validation on (the default in Development), the first execution fails with a scope error.
- **Unused settings.** `Automation.Mode` (`RunModes`) is never read; `Timeout` on `ScheduledAction` and `CommandAction` is never read. Only `ExecutionTimeout` on the automation applies.
- **Shared state is replaced, not merged.** Queue and automation lists are cleared and refilled on each refresh. Overlapping timer callbacks can race on them.

## Checklist

- Stores are registered before `AddAutomationServices`.
- Each condition list starts with an `And` condition.
- Automations are refreshed after every change.
- `ExecuteAsync` callers catch `OperationCanceledException` and check `Succeeded`.
- No automation runs another that can reach it again.
