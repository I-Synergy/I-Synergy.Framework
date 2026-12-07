using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Automations.BackgroundServices;

/// <summary>
/// This class implements a background service for scheduling and executing actions.
/// It takes in an IActionService, AutomationOptions, and an ILogger in its constructor.The IActionService provides methods for refreshing, calculating timespans, and executing actions.The AutomationOptions contains settings like the default queue refresh rate.The ILogger is used to log information.
/// In the StartAsync method, it logs a message about starting the service, calls the IActionService to refresh the tasks, and starts a Timer to periodically call the RefreshQueue method based on the default queue refresh rate from AutomationOptions.
/// The RefreshQueue method calls the IActionService to refresh the tasks again.It then calculates the timespan until the next upcoming task using the service.If there is an upcoming task, it starts a Timer to call the ExecuteTask method when the timespan expires.Otherwise, it stops any running timer.
/// The ExecuteTask method simply calls the IActionService to execute the passed in IAction task that is ready to run based on its elapsed delay.
/// So in summary, this background service periodically checks for any queued actions that are ready to execute based on their scheduled time, and runs them when ready.It uses the IActionService to handle the actual task management and execution. The background and execution timers drive the periodic refreshing and execution based on configured intervals.
/// </summary>
public class ActionQueuingBackgroundService : IHostedService, IDisposable
{
    private readonly ILogger _logger;
    private readonly AutomationOptions _options;
    private readonly IActionService _service;
    private readonly TimeProvider _timeProvider;

    private ITimer? _backgroundTimer;
    private ITimer? _executionTimer;
    private readonly Lock _timerLock = new();
    private readonly CancellationTokenSource _stoppingCts = new();
    private int _refreshing;

    /// <summary>
    /// Default constructor for the background service.
    /// </summary>
    /// <param name="actionService"></param>
    /// <param name="options"></param>
    /// <param name="logger"></param>
    /// <param name="timeProvider">The clock used for timers. Defaults to <see cref="TimeProvider.System"/>.</param>
    public ActionQueuingBackgroundService(
        IActionService actionService,
        IOptions<AutomationOptions> options,
        ILogger<ActionQueuingBackgroundService> logger,
        TimeProvider? timeProvider = null)
    {
        _service = actionService;
        _options = options.Value;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Starts the background service.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting scheduled action queuing service.");
        await _service.RefreshTasksAsync(cancellationToken);
        _backgroundTimer = _timeProvider.CreateTimer(_ =>
        {
            // Fire-and-forget timer callback: RefreshQueueAsync handles and logs its own exceptions.
            RunInBackground(RefreshQueueAsync);
        }, null, TimeSpan.Zero, _options.DefaultQueueRefreshRate);
    }

    /// <summary>
    /// Stops the background service.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Scheduled action queuing service is stopping.");
        _stoppingCts.Cancel();
        _backgroundTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        ReplaceExecutionTimer(null);
        return Task.CompletedTask;
    }



    /// <summary>
    /// Refreshes the queue and sets the execution timer to the first available tasks.
    /// </summary>
    private async Task RefreshQueueAsync(CancellationToken cancellationToken = default)
    {
        // A refresh that is still running is not overlapped by the next timer tick.
        if (Interlocked.Exchange(ref _refreshing, 1) == 1)
            return;

        try
        {
            await _service.RefreshTasksAsync(cancellationToken);

            var result = await _service.CalculateTimespanAsync(cancellationToken);

            if (result.HasValue && result.Value.UpcomingTask is { } upcomingTask && !_stoppingCts.IsCancellationRequested)
            {
                // One shot, due when the action is due. A periodic timer would start the action again on every period.
                var dueTime = result.Value.Expiration < TimeSpan.Zero ? TimeSpan.Zero : result.Value.Expiration;

                ReplaceExecutionTimer(_timeProvider.CreateTimer(state =>
                {
                    // Fire-and-forget timer callback: ExecuteTaskAsync handles and logs its own exceptions.
                    RunInBackground(token => ExecuteTaskAsync(state as IAction, token));
                }, upcomingTask, dueTime, Timeout.InfiniteTimeSpan));
            }
            else
            {
                ReplaceExecutionTimer(null);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error refreshing automation queue");
        }
        finally
        {
            Interlocked.Exchange(ref _refreshing, 0);
        }
    }

    /// <summary>
    /// Executes task when task delay has elapsed.
    /// </summary>
    /// <param name="action"></param>
    /// <param name="cancellationToken"></param>
    private async Task ExecuteTaskAsync(IAction? action, CancellationToken cancellationToken = default)
    {
        try
        {
            if (action is not null)
                await _service.ExcecuteActionAsync(action, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing automation action");
        }
    }

    /// <summary>
    /// Starts an operation that must not be awaited by a timer callback.
    /// Any exception is handled (and logged) inside <paramref name="operation"/>.
    /// </summary>
    /// <param name="operation">The operation to run.</param>
    private void RunInBackground(Func<CancellationToken, Task> operation)
    {
        operation(_stoppingCts.Token).ContinueWith(
            task => _logger.LogError(task.Exception, "Unhandled error in background automation task"),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    /// <summary>
    /// Atomically swaps the execution timer, disposing the previous one so it does not leak
    /// when the queue is refreshed from a timer callback.
    /// </summary>
    private void ReplaceExecutionTimer(ITimer? timer)
    {
        ITimer? previous;

        lock (_timerLock)
        {
            previous = _executionTimer;
            _executionTimer = timer;
        }

        previous?.Dispose();
    }

    /// <summary>
    /// Disposes timers.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            ReplaceExecutionTimer(null);
            _backgroundTimer?.Dispose();
            _stoppingCts.Dispose();
        }
    }
}
