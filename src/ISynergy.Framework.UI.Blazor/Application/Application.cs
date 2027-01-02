using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Commands.Base;
using ISynergy.Framework.Mvvm.Events;
using ISynergy.Framework.Mvvm.Messages;
using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Options;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Globalization;


namespace ISynergy.Framework.UI;

public abstract class Application : ComponentBase, IDisposable
{
    private const string ExceptionMessageTemplate = "{ExceptionMessage}";
    private const string ExceptionHandlerErrorMessage = "Error in exception handler";
    protected readonly IExceptionHandlerService _exceptionHandlerService;
    protected readonly ICommonServices _commonServices;
    protected readonly IDialogService _dialogService;
    protected readonly INavigationService _navigationService;
    protected readonly ISettingsService _settingsService;
    protected readonly IApplicationLifecycleService _lifecycleService;
    protected readonly ILogger<Application> _logger;
    protected readonly IMessengerService _messengerService;
    protected readonly IConfiguration _configuration;

    protected readonly ApplicationFeatures? _features;

    // Blazor Server gives every circuit a synchronization context of its own. Blazor WebAssembly has none.
    private readonly SynchronizationContext? _synchronizationContext = SynchronizationContext.Current;

    private int _lastErrorMessage = 0;
    private bool _isDisposing = false;

    // Use ConcurrentDictionary for thread-safe access and limit size to prevent unbounded growth
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Exception> _processedExceptions =
        new System.Collections.Concurrent.ConcurrentDictionary<string, Exception>();
    private const int MaxProcessedExceptions = 100;

    /// <summary>
    /// Default constructor.
    /// </summary>
    protected Application(
        ICommonServices commonServices,
        ApplicationServices applicationServices,
        IExceptionHandlerService exceptionHandlerService,
        IMessengerService messengerService,
        IOptions<ApplicationFeatures> features,
        IConfiguration configuration,
        ILogger<Application> logger)
        : base()
    {
        ArgumentNullException.ThrowIfNull(applicationServices);

        _commonServices = commonServices;
        _settingsService = applicationServices.SettingsService;
        _dialogService = applicationServices.DialogService;
        _navigationService = applicationServices.NavigationService;
        _exceptionHandlerService = exceptionHandlerService;
        _lifecycleService = applicationServices.LifecycleService;
        _messengerService = messengerService;
        _features = features?.Value;
        _configuration = configuration;
        _logger = logger;

        try
        {
            _logger.LogTrace("Setting up services and global exception handler.");

            AppDomain.CurrentDomain.FirstChanceException += CurrentDomain_FirstChanceException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
            CommandExceptionDispatcher.UnhandledCommandException += CommandExceptionDispatcher_UnhandledCommandException;

            // Pass a timeout to limit the execution time.
            // Not specifying a timeout for regular expressions is security - sensitivecsharpsquid:S6444
            AppDomain.CurrentDomain.SetData("REGEX_DEFAULT_MATCH_TIMEOUT", TimeSpan.FromMilliseconds(100));

            _commonServices.BusyService.StartBusy();

            if (_settingsService.LocalSettings is not null && !string.IsNullOrEmpty(_settingsService.LocalSettings.Language))
                _settingsService.LocalSettings.Language.SetLocalizationLanguage();

            _lifecycleService.ApplicationLoaded += LifecycleService_ApplicationLoaded;

            _messengerService.Register<ShowInformationMessage>(this, async m =>
            {
                await _dialogService.ShowInformationAsync(m.Content.Message, m.Content.Title);
            });

            _messengerService.Register<ShowWarningMessage>(this, async m =>
            {
                await _dialogService.ShowWarningAsync(m.Content.Message, m.Content.Title);
            });

            _messengerService.Register<ShowErrorMessage>(this, async m =>
            {
                await _dialogService.ShowErrorAsync(m.Content.Message, m.Content.Title);
            });

            // Initialize environment variables from configuration and command-line parameters
            InitializeEnvironmentVariables();
        }
        catch (Exception ex)
        {
            // Last resort exception handling if logger isn't available
            Debug.WriteLine($"Fatal error in Application constructor: {ex}");
            throw;
        }
    }

    /// <summary>
    /// Called when the application is fully loaded (UI ready + initialization complete).
    /// Override or subscribe to this event to handle post-load operations.
    /// </summary>
    protected virtual void OnApplicationLoaded(object? sender, EventArgs e)
    {
        _logger?.LogTrace("Application lifecycle event: ApplicationLoaded raised");
    }

    /// <summary>
    /// Forwards the lifecycle event to <see cref="OnApplicationLoaded"/>. The constructor subscribes to this
    /// non-virtual forwarder so no virtual member is registered while the instance is being constructed.
    /// </summary>
    private void LifecycleService_ApplicationLoaded(object? sender, EventArgs e) => OnApplicationLoaded(sender, e);

    /// <summary>
    /// Initializes environment variables from appsettings.json with command-line parameter override.
    /// </summary>
    protected void InitializeEnvironmentVariables()
    {
        try
        {
            _logger?.LogTrace("Initializing environment variables");

            // Prefer constructor-injected configuration (DIP compliance)
            // Fall back to ServiceLocator only if not provided via constructor
            var environmentFromConfig = _configuration[nameof(Environment)];

            if (!string.IsNullOrEmpty(environmentFromConfig))
            {
                var normalizedEnvironment = NormalizeEnvironmentValue(environmentFromConfig);
                Environment.SetEnvironmentVariable(nameof(Environment), normalizedEnvironment);
                _logger?.LogTrace("Environment variable set from configuration: {Environment}", normalizedEnvironment);
            }

            // Handle command-line parameters which override configuration
            HandleCommandArguments();
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error during environment variable initialization");
        }
    }

    /// <summary>
    /// Normalizes environment value to proper casing (e.g., "development" -> "Development").
    /// </summary>
    private static string NormalizeEnvironmentValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value;

        return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(value.ToLowerInvariant());
    }

    /// <summary>
    /// Handles environment and country parameters from command line arguments.
    /// Command-line parameters override configuration values.
    /// </summary>
    protected virtual void HandleCommandArguments()
    {
        var commandLineArgs = Environment.GetCommandLineArgs();

        foreach (var arg in commandLineArgs.EnsureNotNull())
        {
            if (string.IsNullOrEmpty(arg))
                continue;

            // Look for query string format arguments (e.g., "?environment=development&country=nl")
            if (arg.Contains('?'))
            {
                var environmentValue = arg.ExtractQueryParameter(nameof(Environment));

                if (!string.IsNullOrEmpty(environmentValue))
                {
                    var normalizedEnvironment = NormalizeEnvironmentValue(environmentValue);
                    Environment.SetEnvironmentVariable(nameof(Environment), normalizedEnvironment);
                    _logger?.LogTrace("Environment variable overridden from command-line: {Environment}", normalizedEnvironment);
                }
            }
            else
            {
                _logger?.LogTrace("Command line argument: {Argument}", arg);
            }
        }
    }

    /// <summary>
    /// Tells whether the exception event that is being handled was raised by this application instance. The events are
    /// process-wide, and on Blazor Server every circuit has an application instance in the same process.
    /// </summary>
    /// <returns>
    /// <c>true</c> when the application has no synchronization context (Blazor WebAssembly), or when the event is raised
    /// on the synchronization context on which the application was created; otherwise, <c>false</c>.
    /// </returns>
    /// <remarks>Override it to return <c>true</c> in a host that runs one application per process.</remarks>
    protected virtual bool IsRaisedByThisApplication() =>
        _synchronizationContext is null || ReferenceEquals(_synchronizationContext, SynchronizationContext.Current);

    /// <summary>
    /// Handles the first chance exception event. Exceptions of other application instances are ignored.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    protected virtual void CurrentDomain_FirstChanceException(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
    {
        if (_isDisposing || !IsRaisedByThisApplication())
            return;

        // Create a unique key for this exception to prevent duplicates
        string exceptionKey = $"{e.Exception.GetType().FullName}:{e.Exception.Message}:{e.Exception.StackTrace?.GetHashCode()}";

        // Check if we've already processed this exact exception
        if (_processedExceptions.ContainsKey(exceptionKey))
            return;

        // Limit dictionary size to prevent unbounded growth
        // Use TryAdd to avoid race conditions, and only clear if we exceed the limit
        if (_processedExceptions.Count >= MaxProcessedExceptions)
        {
            // Clear the dictionary if it's too large - this is thread-safe with ConcurrentDictionary
            // but we do it infrequently to minimize performance impact
            _processedExceptions.Clear();
        }

        // TryAdd is thread-safe and returns false if key already exists
        _processedExceptions.TryAdd(exceptionKey, e.Exception);

        if (_exceptionHandlerService is not null)
        {
            try
            {
                _exceptionHandlerService.HandleException(e.Exception);
            }
            catch (Exception handlerEx)
            {
                // If exception handler fails, log directly
                _logger?.LogError(handlerEx, ExceptionHandlerErrorMessage);
            }
        }
        else
        {
            if (e.Exception.HResult != _lastErrorMessage)
            {
                _lastErrorMessage = e.Exception.HResult;
                _logger?.LogCritical(e.Exception, ExceptionMessageTemplate, e.Exception.ToMessage(Environment.StackTrace));
            }
        }
    }

    /// <summary>
    /// Handles the unobserved task exception event.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    protected virtual void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        if (_isDisposing)
        {
            e.SetObserved();
            return;
        }

        // Without a known application instance the exception is only logged, not shown to a user.
        if (_exceptionHandlerService is not null && IsRaisedByThisApplication())
        {
            try
            {
                _exceptionHandlerService.HandleException(e.Exception);
            }
            catch (Exception handlerEx)
            {
                // If exception handler fails, log directly
                _logger?.LogError(handlerEx, ExceptionHandlerErrorMessage);
            }
        }
        else
            _logger?.LogCritical(e.Exception, ExceptionMessageTemplate, e.Exception.ToMessage(Environment.StackTrace));

        e.SetObserved();
    }

    /// <summary>
    /// Handles the unhandled exception event.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    protected virtual void CurrentDomain_UnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        if (_isDisposing)
            return;

        if (e.ExceptionObject is Exception exception)
        {
            // Without a known application instance the exception is only logged, not shown to a user.
            if (_exceptionHandlerService is not null && IsRaisedByThisApplication())
            {
                try
                {
                    _exceptionHandlerService.HandleException(exception);
                }
                catch (Exception handlerEx)
                {
                    // If exception handler fails, log directly
                    _logger?.LogError(handlerEx, ExceptionHandlerErrorMessage);
                }
            }
            else
                _logger?.LogCritical(exception, ExceptionMessageTemplate, exception.ToMessage(Environment.StackTrace));
        }
    }

    /// <summary>
    /// Handles an exception thrown by a synchronous relay command's execute delegate
    /// (e.g. a plain <c>RelayCommand</c> bound to a UI control). Routing it here instead of
    /// letting it propagate synchronously avoids an unhandled exception on the calling thread.
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    protected virtual void CommandExceptionDispatcher_UnhandledCommandException(object? sender, CommandExceptionEventArgs e)
    {
        if (_isDisposing || !IsRaisedByThisApplication())
            return;

        if (_exceptionHandlerService is not null)
        {
            try
            {
                _exceptionHandlerService.HandleException(e.Exception);
            }
            catch (Exception handlerEx)
            {
                // If exception handler fails, log directly
                _logger?.LogError(handlerEx, ExceptionHandlerErrorMessage);
            }
        }
        else
            _logger?.LogCritical(e.Exception, ExceptionMessageTemplate, e.Exception.ToMessage(Environment.StackTrace));
    }

    /// <summary>
    /// Initializing the application.
    /// </summary>
    /// <returns></returns>
    protected abstract Task InitializeApplicationAsync();

    #region IDisposable
    // Dispose() calls Dispose(true)

#if IOS || MACCATALYST
    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
    /// </summary>
    public new void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
#else
    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
#endif

    // The bulk of the clean-up code is implemented in Dispose(bool)
#if IOS || MACCATALYST
    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected new virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            // free managed resources
            MessageService.Default.Unregister<StyleChangedMessage>(this);
        }

        // free native resources if there are any.
        base.Dispose(disposing);
    }
#else
    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        _isDisposing = true;

        if (disposing)
        {
            try
            {
                _messengerService.Unregister<ShowInformationMessage>(this);
                _messengerService.Unregister<ShowWarningMessage>(this);
                _messengerService.Unregister<ShowErrorMessage>(this);

                _lifecycleService.ApplicationLoaded -= LifecycleService_ApplicationLoaded;

                AppDomain.CurrentDomain.FirstChanceException -= CurrentDomain_FirstChanceException;
                AppDomain.CurrentDomain.UnhandledException -= CurrentDomain_UnhandledException;
                TaskScheduler.UnobservedTaskException -= TaskScheduler_UnobservedTaskException;
                CommandExceptionDispatcher.UnhandledCommandException -= CommandExceptionDispatcher_UnhandledCommandException;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error during disposal");
            }
        }

        // free native resources if there are any.
    }
#endif

    ~Application()
    {
        Dispose(false);
    }
    #endregion
}
