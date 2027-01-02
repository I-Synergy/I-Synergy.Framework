using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Enumerations;
using ISynergy.Framework.Mvvm.Events;
using ISynergy.Framework.Mvvm.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace ISynergy.Framework.UI.Services;

public partial class DialogService : IDialogService, IDisposable
{
    private const string TitleWelcomeKey = "TitleWelcome";
    private const string ExceptionHandlerNotAvailable = "Exception handler service not available for dialog error";
    private const string ExceptionHandlerFailed = "Exception handler failed while processing dialog error";
    private const string ViewModelInitExceptionHandlerFailed = "Exception handler failed while processing viewmodel initialization error";
    private const string ViewModelInitExceptionHandlerNotAvailable = "Exception handler service not available for viewmodel initialization error";
    private const string DialogCreationExceptionHandlerFailed = "Exception handler failed while processing dialog creation error";
    private const string DialogCreationExceptionHandlerNotAvailable = "Exception handler service not available for dialog creation error";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILocalSettings _localSettings;
    private readonly IExceptionHandlerService _exceptionHandlerService;
    private readonly ILanguageService _languageService;
    private readonly ILogger<DialogService> _logger;

    // Enhanced error handling state
    private bool _dialogServiceAvailable = true;
    private int _consecutiveFailures = 0;
    private DateTime _lastFailureTime = DateTime.MinValue;
    private readonly TimeSpan _cooldownPeriod = TimeSpan.FromSeconds(30);
    private readonly int _maxConsecutiveFailures = 3;
    private readonly SemaphoreSlim _dialogSemaphore = new(1, 1);

    /// <summary>
    /// Initializes a new instance of the <see cref="DialogService"/> class.
    /// </summary>
    /// <param name="scopeFactory"></param>
    /// <param name="localSettings"></param>
    /// <param name="exceptionHandlerService"></param>
    /// <param name="languageService">The language service.</param>
    /// <param name="logger">Optional logger for enhanced error handling.</param>
    public DialogService(
        IServiceScopeFactory scopeFactory,
        ILocalSettings localSettings,
        IExceptionHandlerService exceptionHandlerService,
        ILanguageService languageService,
        ILogger<DialogService>? logger = null)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _localSettings = localSettings ?? throw new ArgumentNullException(nameof(localSettings));
        _exceptionHandlerService = exceptionHandlerService ?? throw new ArgumentNullException(nameof(exceptionHandlerService));
        _languageService = languageService ?? throw new ArgumentNullException(nameof(languageService));
        _logger = logger ?? NullLogger<DialogService>.Instance;
    }

    /// <summary>
    /// Shows the error asynchronous.
    /// </summary>
    /// <param name="error">The error.</param>
    /// <param name="title">The title.</param>
    /// <returns>Task&lt;MessageBoxResults&gt;.</returns>
    public Task<MessageBoxResults> ShowErrorAsync(Exception error, string? title = "") =>
        ShowMessageAsync(error.ToMessage(Environment.StackTrace), !string.IsNullOrEmpty(title) ? title : _languageService.GetString("TitleError"), MessageBoxButtons.OK);

    /// <summary>
    /// Shows the error asynchronous.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="title">The title.</param>
    /// <returns>Task&lt;MessageBoxResults&gt;.</returns>
    public Task<MessageBoxResults> ShowErrorAsync(string message, string? title = "") =>
        ShowMessageAsync(message, !string.IsNullOrEmpty(title) ? title : _languageService.GetString("TitleError"), MessageBoxButtons.OK);

    /// <summary>
    /// Shows the information asynchronous.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="title">The title.</param>
    /// <returns>Task&lt;MessageBoxResults&gt;.</returns>
    public Task<MessageBoxResults> ShowInformationAsync(string message, string? title = "") =>
        ShowMessageAsync(message, !string.IsNullOrEmpty(title) ? title : _languageService.GetString("TitleInfo"), MessageBoxButtons.OK);

    /// <summary>
    /// Shows the warning asynchronous.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="title">The title.</param>
    /// <returns>Task&lt;MessageBoxResults&gt;.</returns>
    public Task<MessageBoxResults> ShowWarningAsync(string message, string? title = "") =>
        ShowMessageAsync(message, !string.IsNullOrEmpty(title) ? title : _languageService.GetString("TitleWarning"), MessageBoxButtons.OK);

    /// <summary>
    /// Shows the greeting asynchronous.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>Task.</returns>
    public Task ShowGreetingAsync(string name)
    {
        if (DateTime.Now.Hour >= 0 && DateTime.Now.Hour < 6)
        {
            return ShowMessageAsync(string.Format(_languageService.GetString("Greeting_Night"), name),
                _languageService.GetString(TitleWelcomeKey), MessageBoxButtons.OK);
        }

        if (DateTime.Now.Hour >= 6 && DateTime.Now.Hour < 12)
        {
            return ShowMessageAsync(string.Format(_languageService.GetString("Greeting_Morning"), name),
                _languageService.GetString(TitleWelcomeKey), MessageBoxButtons.OK);
        }
        if (DateTime.Now.Hour >= 12 && DateTime.Now.Hour < 18)
        {
            return ShowMessageAsync(string.Format(_languageService.GetString("Greeting_Afternoon"), name),
                _languageService.GetString(TitleWelcomeKey), MessageBoxButtons.OK);
        }
        return ShowMessageAsync(string.Format(_languageService.GetString("Greeting_Evening"), name),
            _languageService.GetString(TitleWelcomeKey), MessageBoxButtons.OK);
    }

    /// <summary>
    /// show an Content Dialog with comprehensive error handling.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="title">The title.</param>
    /// <param name="buttons">The buttons.</param>
    /// <param name="notificationTypes"></param>
    /// <returns>MessageBoxResults.</returns>
    public Task<MessageBoxResults> ShowMessageAsync(string message, string title, MessageBoxButtons buttons = MessageBoxButtons.OK, NotificationTypes notificationTypes = NotificationTypes.Default) =>
        ShowMessageAsync(message, title, buttons, MessageBoxResults.None, notificationTypes);

    /// <inheritdoc />
    public async Task<MessageBoxResults> ShowMessageAsync(string message, string title, MessageBoxButtons buttons, MessageBoxResults defaultResult, NotificationTypes notificationTypes = NotificationTypes.Default)
    {
        buttons.EnsureOffers(defaultResult);

        // The MAUI head renders plain dialogs and has no notification channel, so the requested
        // notification types are recorded for diagnostics rather than changing the presentation.
        _logger.LogTrace("Showing dialog '{Title}' with notification types {NotificationTypes}", title, notificationTypes);

        // Input validation
        if (string.IsNullOrWhiteSpace(message))
        {
            _logger.LogWarning("Attempted to show dialog with empty message");
            return MessageBoxResults.None;
        }

        // Circuit breaker pattern: Check if service is in cooldown
        if (!_dialogServiceAvailable && DateTime.UtcNow - _lastFailureTime < _cooldownPeriod)
        {
            _logger.LogWarning("DialogService in cooldown period. Message: {Title} - {Message}", title, message);
            await TryFallbackNotificationAsync(message, title);
            return MessageBoxResults.None;
        }

        // Try to recover after cooldown period
        if (!_dialogServiceAvailable && DateTime.UtcNow - _lastFailureTime >= _cooldownPeriod)
        {
            _logger.LogInformation("Attempting to recover DialogService after cooldown period");
            _dialogServiceAvailable = true;
            _consecutiveFailures = 0;
        }

        // Use semaphore to prevent multiple dialogs
        await _dialogSemaphore.WaitAsync();

        try
        {
            return await ShowMessageWithRetryAsync(
                message,
                title,
                buttons,
                defaultResult);
        }
        finally
        {
            _dialogSemaphore.Release();
        }
    }

    private async Task<MessageBoxResults> ShowMessageWithRetryAsync(string message, string title, MessageBoxButtons buttons, MessageBoxResults defaultResult, int retryCount = 0)
    {
        const int maxRetries = 2;

        try
        {
            // Ensure we're on the main thread
            if (!MainThread.IsMainThread)
            {
                return await MainThread.InvokeOnMainThreadAsync(async () =>
                    await ShowMessageInternalAsync(message, title, buttons, defaultResult));
            }
            else
            {
                return await ShowMessageInternalAsync(message, title, buttons, defaultResult);
            }
        }
        catch (Exception ex) when (IsRecoverableDialogException(ex) && retryCount < maxRetries)
        {
            _logger.LogWarning(ex, "Dialog failed, attempting retry {RetryCount}/{MaxRetries}", retryCount + 1, maxRetries);

            // Brief delay before retry
            await Task.Delay(TimeSpan.FromMilliseconds(100 * (retryCount + 1)));

            return await ShowMessageWithRetryAsync(message, title, buttons, defaultResult, retryCount + 1);
        }
        catch (Exception ex) when (IsCriticalDialogException(ex))
        {
            await HandleCriticalDialogFailureAsync(ex, message, title);
            return MessageBoxResults.None;
        }
        catch (Exception ex)
        {
            await HandleDialogFailureAsync(ex, message, title);
            return MessageBoxResults.None;
        }
    }

    private async Task<MessageBoxResults> ShowMessageInternalAsync(string message, string title, MessageBoxButtons buttons, MessageBoxResults defaultResult)
    {
        // Additional safety check right before showing dialog
        if (Application.Current == null ||
            Application.Current?.Windows.Count == 0 ||
            Application.Current?.Windows[0] == null ||
            Application.Current?.Windows[0].Page == null)
            throw new InvalidOperationException("Main page not available for dialog display");

        // Add timeout to dialog operations
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        try
        {
            if (Application.Current?.Windows[0].Page is Page page)
            {
                switch (buttons)
                {
                    case MessageBoxButtons.OKCancel:
                        var okCancelResult = await ShowQuestionAsync(
                            page,
                            title,
                            message,
                            _languageService.GetString("Ok"),
                            _languageService.GetString("Cancel"),
                            defaultResult);

                        return okCancelResult ? MessageBoxResults.OK : MessageBoxResults.Cancel;

                    case MessageBoxButtons.YesNo:
                        var yesNoResult = await ShowQuestionAsync(
                            page,
                            title,
                            message,
                            _languageService.GetString("Yes"),
                            _languageService.GetString("No"),
                            defaultResult);

                        return yesNoResult ? MessageBoxResults.Yes : MessageBoxResults.No;

                    default:
                        await page.DisplayAlertAsync(
                            title ?? "",
                            message,
                            _languageService.GetString("Ok"));

                        return MessageBoxResults.OK;
                }
            }

            return MessageBoxResults.Cancel;
        }
        catch (OperationCanceledException ex) when (cts.Token.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Dialog operation timed out after 30 seconds");
            throw new TimeoutException("Dialog operation timed out");
        }
    }

    /// <summary>
    /// Shows a question with two answers. MAUI's own alert cannot select an answer, so Windows shows its own dialog
    /// when the caller asks for one; the other platforms have no such setting and ignore it.
    /// </summary>
    private static Task<bool> ShowQuestionAsync(Page page, string title, string message, string accept, string cancel, MessageBoxResults defaultResult)
    {
#if WINDOWS
        if (defaultResult != MessageBoxResults.None)
            return ShowPlatformQuestionAsync(page, title, message, accept, cancel, defaultResult);
#else
        _ = defaultResult;
#endif
        return page.DisplayAlertAsync(title, message, accept, cancel);
    }

    private static bool IsRecoverableDialogException(Exception exception)
    {
        return exception switch
        {
            InvalidOperationException when exception.Message.Contains("UI thread") => true,
            InvalidOperationException when exception.Message.Contains("MainPage") => true,
            TimeoutException => true,
            _ => false
        };
    }

    private static bool IsCriticalDialogException(Exception exception)
    {
        return exception switch
        {
            OutOfMemoryException => true,
            StackOverflowException => true,
            AccessViolationException => true,
            AppDomainUnloadedException => true,
            _ when exception.Source == "WinRT.Runtime" && exception.Message.Contains("current state") => true,
            _ => false
        };
    }

    private async Task HandleCriticalDialogFailureAsync(Exception ex, string message, string title)
    {
        _consecutiveFailures = _maxConsecutiveFailures; // Immediately disable service
        _dialogServiceAvailable = false;
        _lastFailureTime = DateTime.UtcNow;

        _logger.LogCritical(ex, "Critical dialog service failure. Service disabled. Message: {Title} - {Message}", title, message);

        // Try emergency fallback
        await TryEmergencyFallbackAsync(message, title);
    }

    private async Task HandleDialogFailureAsync(Exception ex, string message, string title)
    {
        _consecutiveFailures++;

        if (_consecutiveFailures >= _maxConsecutiveFailures)
        {
            _dialogServiceAvailable = false;
            _lastFailureTime = DateTime.UtcNow;
            _logger.LogError(ex, "DialogService disabled after {FailureCount} consecutive failures. Message: {Title} - {Message}",
                _consecutiveFailures, title, message);
        }
        else
        {
            _logger.LogWarning(ex, "Dialog service failure {FailureCount}/{MaxFailures}. Message: {Title} - {Message}",
                _consecutiveFailures, _maxConsecutiveFailures, title, message);
        }

        await TryFallbackNotificationAsync(message, title);
    }

    private async Task TryFallbackNotificationAsync(string message, string title)
    {
        // Progressive fallback strategy
        var attempts = new Func<Task<bool>>[]
        {
            () => TryConsoleNotificationAsync(message, title),
            () => TryDebugNotificationAsync(message, title),
            () => TryEventLogNotificationAsync(message, title),
            () => TryFileNotificationAsync(message, title)
        };

        foreach (var attempt in attempts)
        {
            try
            {
                if (await attempt())
                {
                    _logger.LogInformation("Fallback notification successful for: {Title} - {Message}", title, message);
                    return;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Fallback notification method failed");
            }
        }

        _logger.LogError("All fallback notification methods failed for: {Title} - {Message}", title, message);
    }

    private async Task TryEmergencyFallbackAsync(string message, string title)
    {
        try
        {
            // Last resort: write to multiple outputs simultaneously
            var tasks = new[]
            {
                Task.Run(() => Console.WriteLine("CRITICAL ERROR: {0} - {1}", title, message)),
                Task.Run(() => System.Diagnostics.Debug.WriteLine("CRITICAL ERROR: {0} - {1}", title, message)),
                Task.Run(() => System.Diagnostics.Trace.WriteLine($"CRITICAL ERROR: {title} - {message}"))
            };

            await Task.WhenAll(tasks);
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Emergency fallback failed for critical error: {Title} - {Message}", title, message);
        }
    }

    private static async Task<bool> TryConsoleNotificationAsync(string message, string title)
    {
        await Task.Run(() => Console.WriteLine("DIALOG: {0} - {1}", title, message));
        return true;
    }

    private static async Task<bool> TryDebugNotificationAsync(string message, string title)
    {
        await Task.Run(() => System.Diagnostics.Debug.WriteLine("DIALOG: {0} - {1}", title, message));
        return true;
    }

    private static Task<bool> TryEventLogNotificationAsync(string message, string title)
    {
        var handled = false;
#if WINDOWS
        WritePlatformEventLog(message, title, ref handled);
#else
        _ = (message, title);
#endif
        return Task.FromResult(handled);
    }

#if WINDOWS
    /// <summary>
    /// Writes the notification to the Windows application event log; other heads fall back to the file log.
    /// </summary>
    /// <param name="message">Dialog message.</param>
    /// <param name="title">Dialog title.</param>
    /// <param name="handled">Set when the platform log accepted the entry.</param>
    static partial void WritePlatformEventLog(string message, string title, ref bool handled);
#endif

    private static async Task<bool> TryFileNotificationAsync(string message, string title)
    {
        try
        {
            var logPath = Path.Combine(FileSystem.AppDataDirectory, "dialog_fallback.log");
            var logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - {title}: {message}{Environment.NewLine}";

            await File.AppendAllTextAsync(logPath, logEntry);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Shows the dialog asynchronous.
    /// </summary>
    /// <typeparam name="TEntity">The type of the t entity.</typeparam>
    /// <param name="window">The window.</param>
    /// <param name="viewmodel">The viewmodel.</param>
    /// <returns>Task&lt;System.Boolean&gt;.</returns>
    public async Task ShowDialogAsync<TEntity>(IWindow window, IViewModelDialog<TEntity> viewmodel)
    {
        await _dialogSemaphore.WaitAsync();
        try
        {
            await ShowDialogAsyncInternal<TEntity>(window, viewmodel);
        }
        finally
        {
            _dialogSemaphore.Release();
        }
    }

    /// <summary>
    /// Shows the dialog asynchronous.
    /// </summary>
    /// <typeparam name="TEntity">The type of the t entity.</typeparam>
    /// <param name="type">The type.</param>
    /// <param name="viewmodel">The viewmodel.</param>
    /// <returns>Task&lt;System.Boolean&gt;.</returns>
    public async Task ShowDialogAsync<TEntity>([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type type, IViewModelDialog<TEntity> viewmodel)
    {
        await _dialogSemaphore.WaitAsync();
        try
        {
            await ShowDialogAsyncInternal<TEntity>(type, viewmodel);
        }
        finally
        {
            _dialogSemaphore.Release();
        }
    }

    /// <inheritdoc />
    public async Task ShowDialogAsync<TWindow, TViewModel, TEntity>(
        TEntity e,
        Func<TEntity, Task> submittedEventHandler,
        Func<Task>? cancelledEventHandler = null,
        Func<Task>? closedEventHandler = null,
        Action<TViewModel>? initialization = null)
        where TWindow : IWindow
        where TViewModel : IViewModelDialog<TEntity>
    {
        await _dialogSemaphore.WaitAsync();
        try
        {
            await ShowDialogAsyncInternal<TWindow, TViewModel, TEntity>(
                viewModel => viewModel.SetSelectedItem(e),
                submittedEventHandler, cancelledEventHandler, closedEventHandler, initialization, hasEntity: true);
        }
        finally
        {
            _dialogSemaphore.Release();
        }
    }

    /// <inheritdoc />
    public async Task ShowDialogAsync<TWindow, TViewModel, TEntity>(
        Func<TEntity, Task> submittedEventHandler,
        Func<Task>? cancelledEventHandler = null,
        Func<Task>? closedEventHandler = null,
        Action<TViewModel>? initialization = null)
        where TWindow : IWindow
        where TViewModel : IViewModelDialog<TEntity>
    {
        await _dialogSemaphore.WaitAsync();
        try
        {
            await ShowDialogAsyncInternal<TWindow, TViewModel, TEntity>(
                null, submittedEventHandler, cancelledEventHandler, closedEventHandler, initialization, hasEntity: false);
        }
        finally
        {
            _dialogSemaphore.Release();
        }
    }

    /// <remarks>
    /// The <paramref name="window"/> must already be resolved from the caller's DI scope together
    /// with the <paramref name="viewmodel"/>. Both share the same scope so they are disposed
    /// together when the dialog closes — no additional scope is created here.
    /// </remarks>
    private async Task ShowDialogAsyncInternal<TEntity>(IWindow window, IViewModelDialog<TEntity> viewmodel)
    {
        try
        {
            if (window is Window dialog)
            {
                // Window was already resolved from the caller's scope (same scope as the ViewModel).
                // No additional scope or Closed handler is needed — the caller manages the scope
                // lifecycle and disposes both the ViewModel and the Window when Closed fires.
                await CreateDialogAsync(dialog, viewmodel);
            }
            else
            {
                _logger.LogError("Dialog is not of type Window: {DialogType}", window?.GetType().Name ?? "null");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error showing dialog for window type {WindowType}", window.GetType().Name);

            bool handled = false;

            try
            {
                _exceptionHandlerService.HandleException(ex);
                handled = true;
            }
            catch (Exception handlerEx)
            {
                // Log failure of exception handler but suppress original exception to prevent app crash
                _logger.LogError(handlerEx, ExceptionHandlerFailed);
            }

            // Suppress exception if it was successfully handled or if handler is not available
            // This prevents app crashes while still allowing the handler to show user-friendly messages
            if (!handled)
            {
                _logger.LogWarning(ExceptionHandlerNotAvailable);
            }
        }
    }

    /// <summary>
    /// Shared implementation for the entity and no-entity dialog overloads.
    /// </summary>
    private async Task ShowDialogAsyncInternal<TWindow, TViewModel, TEntity>(
        Action<IViewModelDialog<TEntity>>? configure,
        Func<TEntity, Task> submittedEventHandler,
        Func<Task>? cancelledEventHandler,
        Func<Task>? closedEventHandler,
        Action<TViewModel>? initialization,
        bool hasEntity)
        where TWindow : IWindow
        where TViewModel : IViewModelDialog<TEntity>
    {
        var scope = _scopeFactory.CreateScope();
        try
        {
            if (scope.ServiceProvider.GetRequiredService(typeof(TViewModel)) is IViewModelDialog<TEntity> viewmodel &&
                scope.ServiceProvider.GetRequiredService(typeof(TWindow)) is Window dialog)
            {
                initialization?.Invoke((TViewModel)viewmodel);
                configure?.Invoke(viewmodel);

                WireDialogHandlers(viewmodel, scope, dialog, new DialogTypeNames(typeof(TWindow).Name, typeof(TViewModel).Name), submittedEventHandler, cancelledEventHandler, closedEventHandler);

                await CreateDialogAsync(dialog, viewmodel);
            }
            else
            {
                scope.Dispose();
            }
        }
        catch (Exception ex)
        {
            scope.Dispose();
            ReportDialogFailure(ex, typeof(TWindow).Name, typeof(TViewModel).Name, typeof(TEntity).Name, hasEntity);
        }
    }


    private async Task ShowDialogAsyncInternal<TEntity>([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type type, IViewModelDialog<TEntity> viewmodel)
    {
        try
        {
            // Create the Window via ActivatorUtilities so it is NOT tracked by a DI
            // scope. The ViewModel was resolved from the caller's scope (or the root)
            // and must not be paired with a Window from a second scope. The Window
            // lifecycle is managed explicitly by CreateDialogAsync (disposed in
            // viewModelClosedHandler via windowRef?.Dispose()).
            using var tempScope = _scopeFactory.CreateScope();
            var dialog = ActivatorUtilities.CreateInstance(tempScope.ServiceProvider, type) as Window;

            if (dialog is not null)
            {
                await CreateDialogAsync(dialog, viewmodel);
            }
            else
            {
                _logger.LogError("Failed to create dialog of type {DialogType}", type.Name);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error showing dialog for type {DialogType}", type.Name);

            bool handled = false;

            try
            {
                _exceptionHandlerService.HandleException(ex);
                handled = true;
            }
            catch (Exception handlerEx)
            {
                // Log failure of exception handler but suppress original exception to prevent app crash
                _logger.LogError(handlerEx, ExceptionHandlerFailed);
            }

            // Suppress exception if it was successfully handled or if handler is not available
            // This prevents app crashes while still allowing the handler to show user-friendly messages
            if (!handled)
            {
                _logger.LogWarning(ExceptionHandlerNotAvailable);
            }
        }
    }

    /// <summary>
    /// The window and view model type names that identify a dialog in log messages.
    /// </summary>
    private readonly record struct DialogTypeNames(string WindowTypeName, string ViewModelTypeName);

    /// <summary>
    /// Subscribes the shared Submitted/Cancelled/Closed handlers (including scope disposal) to a dialog view model.
    /// </summary>
    private void WireDialogHandlers<TEntity>(
        IViewModelDialog<TEntity> viewmodel,
        IServiceScope scope,
        Window? dialog,
        DialogTypeNames names,
        Func<TEntity, Task> submittedEventHandler,
        Func<Task>? cancelledEventHandler,
        Func<Task>? closedEventHandler)
    {
        var (windowTypeName, viewModelTypeName) = names;

        EventHandler<SubmitEventArgs<TEntity>>? onSubmittedHandler = null;
        onSubmittedHandler = (_, args) =>
        {
            HandleDialogSubmittedAsync(args.Result, submittedEventHandler, windowTypeName, viewModelTypeName).SafeFireAndForget();
        };
        viewmodel.Submitted += onSubmittedHandler;

        EventHandler? onCancelledHandler = null;
        if (cancelledEventHandler is not null)
        {
            onCancelledHandler = (_, _) =>
            {
                HandleDialogCancelledAsync(cancelledEventHandler, windowTypeName, viewModelTypeName).SafeFireAndForget();
            };
            viewmodel.Cancelled += onCancelledHandler;
        }

        viewmodel.Closed += (_, _) =>
        {
            if (onSubmittedHandler is not null)
                viewmodel.Submitted -= onSubmittedHandler;

            if (onCancelledHandler is not null)
                viewmodel.Cancelled -= onCancelledHandler;

            if (closedEventHandler is not null)
            {
                HandleDialogClosedAsync(closedEventHandler, windowTypeName, viewModelTypeName).SafeFireAndForget();
            }

            // The dialog is popped asynchronously after this event, so its bindings are still attached.
            // Clear them before the scope (which owns the view model) is disposed.
            DetachDialogWindow(dialog);
            scope.Dispose();
        };
    }

    /// <summary>
    /// Logs a dialog failure and routes it through the exception handler, logging a warning when the
    /// handler itself is unavailable.
    /// </summary>
    private void ReportDialogFailure(Exception ex, string windowTypeName, string viewModelTypeName, string entityTypeName, bool hasEntity)
    {
        if (hasEntity)
            _logger.LogError(ex, "Error showing dialog for {WindowType} with {ViewModelType} and entity {EntityType}",
                windowTypeName, viewModelTypeName, entityTypeName);
        else
            _logger.LogError(ex, "Error showing dialog for {WindowType} with {ViewModelType}",
                windowTypeName, viewModelTypeName);

        bool handled = false;
        try { _exceptionHandlerService.HandleException(ex); handled = true; }
        catch (Exception handlerEx) { _logger.LogError(handlerEx, ExceptionHandlerFailed); }
        if (!handled) _logger.LogWarning(ExceptionHandlerNotAvailable);
    }

    /// <summary>
    /// Shows dialog as an asynchronous operation with enhanced error handling.
    /// </summary>
    /// <typeparam name="TEntity"></typeparam>
    /// <param name="dialog"></param>
    /// <param name="viewmodel"></param>
    /// <returns></returns>
    public async Task CreateDialogAsync<TEntity>(IWindow dialog, IViewModelDialog<TEntity> viewmodel)
    {
        // Note: CreateDialogAsync is protected by semaphore in calling methods (ShowDialogAsync variants)
        // No additional semaphore lock needed here to avoid deadlock
        if (dialog is not Window window)
        {
            _logger.LogError("Dialog is not of type Window: {DialogType}", dialog?.GetType().Name ?? "null");

            // For testing or mock scenarios, try to use the dialog as-is
            // This allows mocks to be used in tests
            try
            {
                // If it's a mock, at least call initialize on the viewmodel
                await viewmodel.InitializeAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing viewmodel");
                HandleExceptionSafely(ex, ViewModelInitExceptionHandlerFailed, ViewModelInitExceptionHandlerNotAvailable);
            }
            return;
        }

        Window? windowRef = null;
        IViewModelDialog<TEntity>? viewModelRef = null;

        EventHandler? viewModelClosedHandler = null;
        viewModelClosedHandler = (_, _) =>
        {
            HandleViewModelClosedAsync(viewModelRef, windowRef, viewModelClosedHandler).SafeFireAndForget();
        };

        try
        {
            windowRef = window;
            viewModelRef = viewmodel;

            if (CultureInfo.GetCultureInfo(_localSettings.Language).TextInfo.IsRightToLeft)
                window.FlowDirection = FlowDirection.RightToLeft;

            window.ViewModel = viewmodel;

            viewmodel.Closed += viewModelClosedHandler;

            try
            {
                await viewmodel.InitializeAsync();
            }
            catch (Exception initEx)
            {
                _logger.LogError(initEx, "Error initializing viewmodel");
                viewmodel.Closed -= viewModelClosedHandler;
                HandleExceptionSafely(initEx, ViewModelInitExceptionHandlerFailed, ViewModelInitExceptionHandlerNotAvailable);
                return;
            }

            await PushDialogModalAsync(window);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating dialog");

            // Cleanup on error
            try
            {
                if (viewModelRef != null)
                {
                    viewModelRef.Closed -= viewModelClosedHandler;
                    viewModelRef.Dispose();
                }
                windowRef?.Dispose();
            }
            catch (Exception cleanupEx)
            {
                _logger.LogError(cleanupEx, "Error during dialog cleanup");
            }

            HandleExceptionSafely(ex, DialogCreationExceptionHandlerFailed, DialogCreationExceptionHandlerNotAvailable);
        }
    }

    /// <summary>
    /// Clears the binding context of a closing dialog window so bindings stop writing into
    /// the dialog view model before its scope is disposed. The window is a page, and its
    /// children inherit the binding context from it.
    /// </summary>
    private static void DetachDialogWindow(Window? dialog)
    {
        if (dialog is not null)
            dialog.BindingContext = null;
    }

    /// <summary>
    /// Pushes the dialog onto the modal navigation stack, detaching the Closed handler and throwing
    /// when the navigation stack is unavailable.
    /// </summary>
    private static async Task PushDialogModalAsync(Window window)
    {
        if (Application.Current?.Windows is [{ Page.Navigation: INavigation navigation }, ..])
        {
            await navigation.PushModalAsync(window, true);
        }
        else
        {
            throw new InvalidOperationException("Cannot show modal dialog - Navigation is not available");
        }
    }

    /// <summary>
    /// Routes an exception through the exception handler, logging a warning when the handler itself
    /// is unavailable or fails, without rethrowing (to avoid crashing the app).
    /// </summary>
    private void HandleExceptionSafely(Exception ex, string handlerFailedMessage, string handlerNotAvailableMessage)
    {
        bool handled = false;

        try
        {
            _exceptionHandlerService.HandleException(ex);
            handled = true;
        }
        catch (Exception handlerEx)
        {
            _logger.LogError(handlerEx, "{Message}", handlerFailedMessage);
        }

        if (!handled)
        {
            _logger.LogWarning("{Message}", handlerNotAvailableMessage);
        }
    }

    #region Event Handlers

    private async Task HandleDialogSubmittedAsync<TEntity>(
        TEntity result,
        Func<TEntity, Task> submittedEventHandler,
        string windowTypeName,
        string viewModelTypeName)
    {
        try
        {
            await submittedEventHandler(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Submit callback failed for {WindowType}/{ViewModelType}",
                windowTypeName, viewModelTypeName);
        }
    }

    private async Task HandleDialogCancelledAsync(
        Func<Task> cancelledEventHandler,
        string windowTypeName,
        string viewModelTypeName)
    {
        try
        {
            await cancelledEventHandler();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cancel callback failed for {WindowType}/{ViewModelType}",
                windowTypeName, viewModelTypeName);
        }
    }

    private async Task HandleDialogClosedAsync(
        Func<Task> closedEventHandler,
        string windowTypeName,
        string viewModelTypeName)
    {
        try
        {
            await closedEventHandler();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Close callback failed for {WindowType}/{ViewModelType}",
                windowTypeName, viewModelTypeName);
        }
    }

    private async Task HandleViewModelClosedAsync<TEntity>(
        IViewModelDialog<TEntity>? viewModel,
        Window? window,
        EventHandler? selfHandler)
    {
        // Unsubscribe first to prevent re-entrant calls
        try
        {
            if (viewModel is not null && selfHandler is not null)
                viewModel.Closed -= selfHandler;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unsubscribing from Closed handler");
        }

        // Popping removes the modal on top, so this dialog has to be that modal. When the platform already dismissed the
        // dialog, a pop would close another one.
        if (window is not null && !await WaitUntilOnTopAsync(window))
        {
            DisposeDialogWindow(window);
            return;
        }

        // Pop the modal. Try without animation first to avoid MAUI rendering issues
        // (e.g. ShadowExtensions.GetAlphaMaskAsync ArgumentException on Windows).
        // Fall back to animated pop if the first attempt fails.
        if (Application.Current?.Windows is [{ Page.Navigation: INavigation navigation }, ..])
        {
            // First attempt: no animation (avoids layout-triggered shadow computation)
            try
            {
                await navigation.PopModalAsync(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "PopModalAsync(false) failed, will try animated pop as fallback");

                // Second attempt: with animation (works when the layout is in a different state)
                try
                {
                    await navigation.PopModalAsync(true);
                }
                catch (Exception fallbackEx)
                {
                    _logger.LogError(fallbackEx, "PopModalAsync(true) also failed; modal may remain visible");
                    _logger.LogWarning("Modal pop failed; the page may still be visible on the navigation stack");
                }
            }
        }
        else
        {
            _logger.LogWarning("Cannot close modal dialog - Navigation is not available");
        }

        // Always clean up window resources, even if PopModalAsync failed.
        // The ViewModel lifecycle is managed by the DI scope (strongly-typed overloads)
        // or the caller (Type/IWindow overloads) — do NOT dispose it here.
        DisposeDialogWindow(window);
    }

    /// <summary>
    /// Waits until a closing dialog is the modal on top. MAUI cannot remove a modal below another one, so a dialog that
    /// closes there is hidden until the modals above it are gone.
    /// </summary>
    /// <param name="window">Dialog that is closing.</param>
    /// <returns><c>false</c> when the dialog is no longer on the modal stack.</returns>
    private static async Task<bool> WaitUntilOnTopAsync(Window window)
    {
        while (true)
        {
            var modalStack = window.Navigation.ModalStack;

            if (!modalStack.Contains(window))
                return false;

            if (ReferenceEquals(modalStack[^1], window))
                return true;

            window.Opacity = 0;
            await WaitForNavigationAsync(window);
        }
    }

    /// <summary>
    /// Waits for the next navigation to or from the dialog.
    /// </summary>
    private static async Task WaitForNavigationAsync(Window window)
    {
        var navigated = new TaskCompletionSource();

        // Dispatched, so that the navigation that raises the event finishes before the dialog is popped.
        void Complete() => window.Dispatcher.Dispatch(() => navigated.TrySetResult());
        void OnNavigatedTo(object? sender, NavigatedToEventArgs e) => Complete();
        void OnNavigatedFrom(object? sender, NavigatedFromEventArgs e) => Complete();

        window.NavigatedTo += OnNavigatedTo;
        window.NavigatedFrom += OnNavigatedFrom;

        try
        {
            await navigated.Task;
        }
        finally
        {
            window.NavigatedTo -= OnNavigatedTo;
            window.NavigatedFrom -= OnNavigatedFrom;
        }
    }

    /// <summary>
    /// Disposes the window of a closed dialog and logs a failure.
    /// </summary>
    private void DisposeDialogWindow(Window? window)
    {
        try
        {
            window?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error disposing window during dialog close");
        }
    }

    #endregion

    #region IDisposable
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dialogSemaphore.Dispose();
        }
    }
    #endregion
}
