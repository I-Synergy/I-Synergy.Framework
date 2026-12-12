using ISynergy.Framework.Automations.Abstractions;
using ISynergy.Framework.Automations.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Automations.BackgroundServices;

/// <summary>
/// This is a background service where automations are run and monitored in an application.
/// It takes in an IAutomationService and ILogger in the constructor.The IAutomationService is used to run and refresh the automations.The ILogger is used to log information messages.
/// The StartAsync method starts up the background service. It logs a message that it is starting, and then calls the IAutomationService to refresh the list of automations.
/// The StopAsync method stops the background service.It just logs a message that it is stopping and returns.
/// The main logic is in StartAsync where it initializes the automation service to start running the automations. The StopAsync method allows gracefully shutting down the background service.
/// The purpose is to have a hosted background service that can run and monitor any automations in an application. It abstracts the initialization and running of the automations into a background service.This allows the rest of the application to not worry about setting up and running the automations.
/// </summary>
public class AutomationBackgroundService : IHostedService, IDisposable
{
    private readonly ILogger _logger;
    private readonly IAutomationService _service;
    private readonly AutomationOptions _options;
    private readonly TimeProvider _timeProvider;
    private ITimer? _refreshTimer;


    /// <summary>
    /// Default constructor for all automations.
    /// </summary>
    /// <param name="automationService">The automation service.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="options">The options; <see cref="AutomationOptions.DefaultRefreshRate"/> sets the refresh interval.</param>
    /// <param name="timeProvider">The clock used for the refresh timer. Defaults to <see cref="TimeProvider.System"/>.</param>
    public AutomationBackgroundService(
        IAutomationService automationService,
        ILogger<AutomationBackgroundService> logger,
        IOptions<AutomationOptions>? options = null,
        TimeProvider? timeProvider = null)
    {
        _service = automationService;
        _logger = logger;
        _options = options?.Value ?? new AutomationOptions();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Starts the automation background service.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting automation service.");
        await _service.RefreshAutomationsAsync(cancellationToken);

        // A zero rate disables the periodic refresh.
        if (_options.DefaultRefreshRate > TimeSpan.Zero)
            _refreshTimer = _timeProvider.CreateTimer(
                _ => RunRefreshInBackground(),
                null,
                _options.DefaultRefreshRate,
                _options.DefaultRefreshRate);
    }

    private void RunRefreshInBackground()
    {
        // Fire-and-forget timer callback: the fault is logged here, not lost.
        _service.RefreshAutomationsAsync().ContinueWith(
            task => _logger.LogError(task.Exception, "Error refreshing automations"),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    /// <summary>
    /// Stops the automation background service.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Automation service is stopping.");
        _refreshTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Disposes resources used by the automation background service.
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
            _refreshTimer?.Dispose();
    }
}
