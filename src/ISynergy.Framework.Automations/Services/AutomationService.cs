using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.Actions;
using ISynergy.Framework.Automations.Options;
using ISynergy.Framework.Core.Extensions;
using Microsoft.Extensions.Logging;
using System.Collections.Immutable;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Automations.Services;

/// <summary>
/// The AutomationService class is responsible for orchestrating automation execution.
/// This service delegates to specialized services for condition validation, queue building, and action execution.
/// </summary>
public class AutomationService : IAutomationService
{
    private readonly ILogger _logger;
    private readonly IAutomationManager _manager;
    private readonly IAutomationConditionValidator _conditionValidator;
    private readonly IActionQueueBuilder _queueBuilder;
    private readonly List<Automation> _automations;

    // The automations running in the current async flow. A nested run of one of them is a cycle.
    private static readonly AsyncLocal<ImmutableHashSet<Guid>?> RunningAutomations = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="AutomationService"/> class.
    /// </summary>
    /// <param name="manager">The automation manager for loading automations.</param>
    /// <param name="conditionValidator">The condition validator service.</param>
    /// <param name="queueBuilder">The action queue builder service.</param>
    /// <param name="logger">The logger.</param>
    public AutomationService(
        IAutomationManager manager,
        IAutomationConditionValidator conditionValidator,
        IActionQueueBuilder queueBuilder,
        ILogger<AutomationService> logger)
    {
        _automations = new List<Automation>();
        _manager = manager;
        _conditionValidator = conditionValidator;
        _queueBuilder = queueBuilder;
        _logger = logger;
    }

    /// <summary>
    /// Gets all automations.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns></returns>
    public async Task RefreshAutomationsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _automations.AddNewRange(await _manager.GetItemsAsync());
    }

    /// <summary>
    /// Validates the conditions of a given automation.
    /// </summary>
    /// <param name="automation">The automation to validate conditions for.</param>
    /// <param name="value">The value to validate against.</param>
    /// <returns>True if all conditions are met; otherwise, false.</returns>
    public Task<bool> ValidateConditionsAsync(Automation automation, object value) =>
        _conditionValidator.ValidateConditionsAsync(automation, value);

    /// <summary>
    /// Executes an automation by validating conditions and executing actions.
    /// </summary>
    /// <param name="automation">The automation to execute.</param>
    /// <param name="value">The value to pass to the automation.</param>
    /// <param name="cancellationTokenSource">The cancellation token source.</param>
    /// <returns>The result of the automation execution.</returns>
    public async Task<ActionResult> ExecuteAsync(Automation automation, object value, CancellationTokenSource cancellationTokenSource)
    {
        if (!automation.IsActive || !await ValidateConditionsAsync(automation, value))
            return new ActionResult(false, value);

        var running = RunningAutomations.Value ?? ImmutableHashSet<Guid>.Empty;

        if (running.Contains(automation.AutomationId))
        {
            _logger.LogWarning("Automation {AutomationId} runs itself. The nested run is skipped.", automation.AutomationId);
            return new ActionResult(false, value);
        }

        RunningAutomations.Value = running.Add(automation.AutomationId);

        try
        {
            return await RunQueueAsync(automation, value, cancellationTokenSource);
        }
        finally
        {
            RunningAutomations.Value = running;
        }
    }

    private async Task<ActionResult> RunQueueAsync(Automation automation, object value, CancellationTokenSource cancellationTokenSource)
    {
        var token = cancellationTokenSource.Token;
        cancellationTokenSource.CancelAfter(automation.ExecutionTimeout);

        try
        {
            using var queue = await _queueBuilder.BuildQueueAsync(automation, value, cancellationTokenSource);

            while (queue.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                var nextTask = queue.Take(token);
                await nextTask.Invoke().ConfigureAwait(false);
            }

            return new ActionResult(true, value);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Automation {AutomationId} failed.", automation.AutomationId);
            return new ActionResult(false, value);
        }
    }
}
