using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.Actions;
using ISynergy.Framework.Automations.Extensions;
using ISynergy.Framework.Automations.Options;
using ISynergy.Framework.Core.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Automations.Services;

/// <summary>
/// Action service.
/// </summary>
public class ActionService : IActionService
{
    private readonly ILogger _logger;
    private readonly IActionManager _manager;
    private readonly List<IAction> _tasks;

    /// <summary>
    /// Default constructor for the background service.
    /// </summary>
    /// <param name="manager"></param>
    /// <param name="logger"></param>
    public ActionService(
        IActionManager manager,
        ILogger<ActionService> logger)
    {
        _tasks = new List<IAction>();
        _manager = manager;
        _logger = logger;
    }

    /// <summary>
    /// Gets all tasks that are still not executed.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns></returns>
    public async Task RefreshTasksAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var items = await _manager.GetItemsAsync();

        // Timer callbacks read the queue, so the list is only changed under the lock.
        lock (_tasks)
            _tasks.AddNewRange(items);
    }

    /// <summary>
    /// Calculates Schedule/Delay expiration when action is saved.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns></returns>
    public async Task<(TimeSpan Expiration, IAction? UpcomingTask)?> CalculateTimespanAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IAction? upcomingTask;
        lock (_tasks)
            upcomingTask = _tasks.FirstOrDefault();

        if (upcomingTask is null)
            return (TimeSpan.Zero, null);

        if (upcomingTask is ScheduledAction scheduledAction)
            return (NotNegative(scheduledAction.ExecutionTime - DateTimeOffset.Now), scheduledAction);

        if (upcomingTask is DelayAction delayAction &&
            await _manager.GetTimePreviousCompletedTaskAsync(delayAction.AutomationId) is { } previousCompletedDateTime)
            return (NotNegative(previousCompletedDateTime.Add(delayAction.Delay) - DateTimeOffset.Now), delayAction);

        // A delay without a previous completion has no start time yet, so nothing is scheduled for it.
        return null;
    }

    private static TimeSpan NotNegative(TimeSpan timespan) => timespan < TimeSpan.Zero ? TimeSpan.Zero : timespan;

    /// <summary>
    /// Executes action.
    /// </summary>
    /// <param name="action"></param>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns></returns>
    public async Task ExcecuteActionAsync(IAction action, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // A failure propagates to the caller; the action is only marked executed when it succeeds.
        await action.ToTask().Invoke();
        await _manager.SetActionExcecutedAsync(action.ActionId);
        _logger.LogInformation("Task with {ActionId} executed", action.ActionId);
    }
}
