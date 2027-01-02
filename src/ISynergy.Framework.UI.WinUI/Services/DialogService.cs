using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Enumerations;
using ISynergy.Framework.Mvvm.Events;
using ISynergy.Framework.Mvvm.Extensions;
using ISynergy.Framework.UI.Services.Base;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Windows.Foundation;

namespace ISynergy.Framework.UI.Services;

public partial class DialogService : BaseDialogService, IDialogService, IDisposable
{
    private const string ButtonStyleErrorMessage = "Failed to set button styles";
    private const string DefaultDialogButtonStyleKey = "DefaultDialogButtonStyle";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILocalSettings _localSettings;
    private readonly ILanguageService _languageService;
    private readonly ILogger<DialogService> _logger;

    private Window? _activeDialog = null;
    private readonly SemaphoreSlim _dialogSemaphore = new SemaphoreSlim(1, 1);

    /// <summary>
    /// Initializes a new instance of the <see cref="DialogService"/> class.
    /// </summary>
    /// <param name="scopeFactory"></param>
    /// <param name="localSettings"></param>
    /// <param name="languageService"></param>
    /// <param name="logger"></param>
    public DialogService(
        IServiceScopeFactory scopeFactory,
        ILocalSettings localSettings,
        ILanguageService languageService,
        ILogger<DialogService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _logger.LogTrace("DialogService instance created with ID: {InstanceId}", Guid.NewGuid());

        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _localSettings = localSettings ?? throw new ArgumentNullException(nameof(localSettings));
        _languageService = languageService ?? throw new ArgumentNullException(nameof(languageService));
    }

    /// <summary>
    /// Shows the error asynchronous.
    /// </summary>
    /// <param name="error">The error.</param>
    /// <param name="title">The title.</param>
    /// <returns>Task&lt;MessageBoxResults&gt;.</returns>
    public Task<MessageBoxResults> ShowErrorAsync(Exception error, string? title = "")
    {
        Argument.IsNotNull(error);

        return ShowMessageAsync(
            error.ToMessage(Environment.StackTrace),
            !string.IsNullOrEmpty(title) ? title : _languageService.GetString("TitleError"),
            MessageBoxButtons.OK);
    }

    /// <summary>
    /// Shows the error asynchronous.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="title">The title.</param>
    /// <returns>Task&lt;MessageBoxResults&gt;.</returns>
    public Task<MessageBoxResults> ShowErrorAsync(string message, string? title = "")
    {
        Argument.IsNotNullOrEmpty(message);

        return ShowMessageAsync(
            message,
            !string.IsNullOrEmpty(title) ? title : _languageService.GetString("TitleError"),
            MessageBoxButtons.OK);
    }

    /// <summary>
    /// Shows the information asynchronous.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="title">The title.</param>
    /// <returns>Task&lt;MessageBoxResults&gt;.</returns>
    public Task<MessageBoxResults> ShowInformationAsync(string message, string? title = "")
    {
        Argument.IsNotNullOrEmpty(message);

        return ShowMessageAsync(
            message,
            !string.IsNullOrEmpty(title) ? title : _languageService.GetString("TitleInfo"),
            MessageBoxButtons.OK);
    }

    /// <summary>
    /// Shows the warning asynchronous.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="title">The title.</param>
    /// <returns>Task&lt;MessageBoxResults&gt;.</returns>
    public Task<MessageBoxResults> ShowWarningAsync(string message, string? title = "")
    {
        Argument.IsNotNullOrEmpty(message);

        return ShowMessageAsync(
            message,
            !string.IsNullOrEmpty(title) ? title : _languageService.GetString("TitleWarning"),
            MessageBoxButtons.OK);
    }

    /// <summary>
    /// Shows the greeting asynchronous.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>Task.</returns>
    public Task ShowGreetingAsync(string name)
    {
        Argument.IsNotNullOrEmpty(name);

        var (message, title) = ResolveGreeting(name, _languageService);
        return ShowMessageAsync(message, title, MessageBoxButtons.OK);
    }

    /// <summary>
    /// show an Content Dialog.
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
        Argument.IsNotNullOrEmpty(message);

        try
        {
            var dialog = new Window()
            {
                Title = title,
                Content = message
            };

            // Safely set XamlRoot
            if (Application.MainWindow is not null && Application.MainWindow.Content is not null)
            {
                try
                {
                    dialog.XamlRoot = Application.MainWindow.Content.XamlRoot;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to set XamlRoot for dialog");
                }
            }

            if (CultureInfo.GetCultureInfo(_localSettings.Language).TextInfo.IsRightToLeft)
                dialog.FlowDirection = FlowDirection.RightToLeft;

            ConfigureDialogButtons(dialog, buttons);
            dialog.DefaultButton = GetDefaultButton(buttons, defaultResult);

            var result = await OpenDialogAsync(dialog);
            dialog.Dispose();

            return MapDialogResult(buttons, result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error showing message dialog");
            return MessageBoxResults.None;
        }
    }

    /// <summary>
    /// Sets the content-dialog button texts and styles for the requested button set.
    /// </summary>
    private void ConfigureDialogButtons(Window dialog, MessageBoxButtons buttons)
    {
        switch (buttons)
        {
            case MessageBoxButtons.OKCancel:
                dialog.PrimaryButtonText = _languageService.GetString("Ok");
                dialog.CloseButtonText = _languageService.GetString("Cancel");
                ApplyButtonStyle(() =>
                {
                    dialog.PrimaryButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
                    dialog.CloseButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
                });
                break;
            case MessageBoxButtons.YesNoCancel:
                dialog.PrimaryButtonText = _languageService.GetString("Yes");
                dialog.SecondaryButtonText = _languageService.GetString("No");
                dialog.CloseButtonText = _languageService.GetString("Cancel");
                ApplyButtonStyle(() =>
                {
                    dialog.PrimaryButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
                    dialog.SecondaryButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
                    dialog.CloseButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
                });
                break;
            case MessageBoxButtons.YesNo:
                dialog.PrimaryButtonText = _languageService.GetString("Yes");
                dialog.CloseButtonText = _languageService.GetString("No");
                ApplyButtonStyle(() =>
                {
                    dialog.PrimaryButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
                    dialog.CloseButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
                });
                break;
            default:
                dialog.CloseButtonText = _languageService.GetString("Ok");
                ApplyButtonStyle(() =>
                {
                    dialog.CloseButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
                });
                break;
        }
    }

    /// <summary>
    /// Applies the configured default dialog button style, logging (but not throwing) if unavailable.
    /// </summary>
    private void ApplyButtonStyle(Action applyStyles)
    {
        try
        {
            applyStyles();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, ButtonStyleErrorMessage);
        }
    }

    /// <summary>
    /// Gets the content-dialog button that answers with <paramref name="defaultResult"/> for the given button set.
    /// </summary>
    private static ContentDialogButton GetDefaultButton(MessageBoxButtons buttons, MessageBoxResults defaultResult) =>
        (buttons, defaultResult) switch
        {
            (_, MessageBoxResults.None) => ContentDialogButton.None,
            (MessageBoxButtons.OKCancel, MessageBoxResults.OK) => ContentDialogButton.Primary,
            (_, MessageBoxResults.Yes) => ContentDialogButton.Primary,
            (MessageBoxButtons.YesNoCancel, MessageBoxResults.No) => ContentDialogButton.Secondary,
            _ => ContentDialogButton.Close
        };

    /// <summary>
    /// Maps a content-dialog result to the framework's message-box result for the given button set.
    /// </summary>
    private static MessageBoxResults MapDialogResult(MessageBoxButtons buttons, ContentDialogResult result) =>
        buttons switch
        {
            MessageBoxButtons.OKCancel => result switch
            {
                ContentDialogResult.Primary => MessageBoxResults.OK,
                _ => MessageBoxResults.Cancel
            },
            MessageBoxButtons.YesNoCancel => result switch
            {
                ContentDialogResult.Primary => MessageBoxResults.Yes,
                ContentDialogResult.Secondary => MessageBoxResults.No,
                _ => MessageBoxResults.Cancel
            },
            MessageBoxButtons.YesNo => result switch
            {
                ContentDialogResult.Primary => MessageBoxResults.Yes,
                _ => MessageBoxResults.No
            },
            _ => MessageBoxResults.OK
        };

    /// <summary>
    /// Shows the dialog asynchronous.
    /// </summary>
    /// <typeparam name="TEntity">The type of the t entity.</typeparam>
    /// <param name="window">The window.</param>
    /// <param name="viewmodel">The viewmodel.</param>
    /// <returns>Task&lt;System.Boolean&gt;.</returns>
    /// <remarks>
    /// The <paramref name="window"/> must already be resolved from the caller's DI scope together
    /// with the <paramref name="viewmodel"/>. Both share the same scope so they are disposed
    /// together when the dialog closes — no additional scope is created here.
    /// </remarks>
    public async Task ShowDialogAsync<TEntity>(IWindow window, IViewModelDialog<TEntity> viewmodel)
    {
        Argument.IsNotNull(window);
        Argument.IsNotNull(viewmodel);

        try
        {
            if (window is Window dialog)
            {
                // Window was already resolved from the caller's scope (same scope as the ViewModel).
                // No additional scope or Closed handler is needed — the caller manages the scope
                // lifecycle and disposes both the ViewModel and the Window when Closed fires.
                await CreateDialogAsync(dialog, viewmodel);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error showing dialog for {WindowType}", window.GetType().Name);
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
        Argument.IsNotNull(type);
        Argument.IsNotNull(viewmodel);

        try
        {
            // Create the Window via ActivatorUtilities so it is NOT tracked by a DI
            // scope. The ViewModel was resolved from the caller's scope and must not
            // be paired with a Window from a second scope. The Window lifecycle is
            // managed explicitly by CreateDialogAsync.
            using var tempScope = _scopeFactory.CreateScope();
            var dialog = ActivatorUtilities.CreateInstance(tempScope.ServiceProvider, type) as Window;

            if (dialog is not null)
                await CreateDialogAsync(dialog, viewmodel);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error showing dialog for {WindowType}", type.Name);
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
        await ShowDialogCoreAsync<TWindow, TViewModel, TEntity>(
            viewModel => viewModel.SetSelectedItem(e),
            submittedEventHandler, cancelledEventHandler, closedEventHandler, initialization, hasEntity: true);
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
        await ShowDialogCoreAsync<TWindow, TViewModel, TEntity>(
            null, submittedEventHandler, cancelledEventHandler, closedEventHandler, initialization, hasEntity: false);
    }

    /// <summary>
    /// Shared implementation for the entity and no-entity dialog overloads.
    /// </summary>
    private async Task ShowDialogCoreAsync<TWindow, TViewModel, TEntity>(
        Action<IViewModelDialog<TEntity>>? configure,
        Func<TEntity, Task> submittedEventHandler,
        Func<Task>? cancelledEventHandler,
        Func<Task>? closedEventHandler,
        Action<TViewModel>? initialization,
        bool hasEntity)
        where TWindow : IWindow
        where TViewModel : IViewModelDialog<TEntity>
    {
        Argument.IsNotNull(submittedEventHandler);

        try
        {
            var scope = _scopeFactory.CreateScope();
            try
            {
                if (scope.ServiceProvider.GetRequiredService(typeof(TViewModel)) is IViewModelDialog<TEntity> viewmodel &&
                    scope.ServiceProvider.GetRequiredService(typeof(TWindow)) is Window dialog)
                {
                    initialization?.Invoke((TViewModel)viewmodel);
                    configure?.Invoke(viewmodel);

                    // Subscribed first, so it runs before the callback that disposes the scope and with it the view
                    // model while the dialog is still closing. A compiled two-way binding writes back when its control
                    // loses focus, so the dialog has to release the view model before that.
                    viewmodel.Closed += (_, _) => dialog.ReleaseViewModel();

                    AttachDialogCallbacks<TWindow, TViewModel, TEntity>(
                        viewmodel, submittedEventHandler, cancelledEventHandler, closedEventHandler, scope);

                    await CreateDialogAsync(dialog, viewmodel);
                }
                else
                {
                    scope.Dispose();
                }
            }
            catch
            {
                scope.Dispose();
                throw;
            }
        }
        catch (Exception ex)
        {
            LogDialogError<TWindow, TViewModel, TEntity>(ex, hasEntity);
        }
    }

    /// <summary>
    /// Wires the submitted, cancelled and closed handlers and disposes the dialog scope when it closes.
    /// </summary>
    private void AttachDialogCallbacks<TWindow, TViewModel, TEntity>(
        IViewModelDialog<TEntity> viewmodel,
        Func<TEntity, Task> submittedEventHandler,
        Func<Task>? cancelledEventHandler,
        Func<Task>? closedEventHandler,
        IServiceScope scope)
        where TWindow : IWindow
        where TViewModel : IViewModelDialog<TEntity>
    {
        EventHandler<SubmitEventArgs<TEntity>>? onSubmitted = null;
        onSubmitted = (_, args) =>
            HandleDialogSubmittedAsync(args.Result, submittedEventHandler, typeof(TWindow).Name, typeof(TViewModel).Name).SafeFireAndForget();
        viewmodel.Submitted += onSubmitted;

        EventHandler? onCancelledHandler = null;
        if (cancelledEventHandler is not null)
        {
            onCancelledHandler = (_, _) =>
                HandleDialogCancelledAsync(cancelledEventHandler, typeof(TWindow).Name, typeof(TViewModel).Name).SafeFireAndForget();
            viewmodel.Cancelled += onCancelledHandler;
        }

        viewmodel.Closed += (_, _) =>
        {
            viewmodel.Submitted -= onSubmitted;

            if (onCancelledHandler is not null)
                viewmodel.Cancelled -= onCancelledHandler;

            if (closedEventHandler is not null)
                HandleDialogClosedAsync(closedEventHandler, typeof(TWindow).Name, typeof(TViewModel).Name).SafeFireAndForget();

            scope.Dispose();
        };
    }

    /// <summary>
    /// Logs a dialog failure, including the entity type when one was supplied.
    /// </summary>
    private void LogDialogError<TWindow, TViewModel, TEntity>(Exception ex, bool hasEntity)
        where TWindow : IWindow
        where TViewModel : IViewModelDialog<TEntity>
    {
        if (hasEntity)
            _logger.LogError(ex, "Error showing dialog for {WindowType} with {ViewModelType} and entity {EntityType}",
                typeof(TWindow).Name, typeof(TViewModel).Name, typeof(TEntity).Name);
        else
            _logger.LogError(ex, "Error showing dialog for {WindowType} with {ViewModelType}",
                typeof(TWindow).Name, typeof(TViewModel).Name);
    }

    /// <summary>
    /// Shows dialog as an asynchronous operation.
    /// </summary>
    /// <typeparam name="TEntity">The type of the t entity.</typeparam>
    /// <param name="dialog">The dialog.</param>
    /// <param name="viewmodel">The viewmodel.</param>
    public async Task CreateDialogAsync<TEntity>(IWindow dialog, IViewModelDialog<TEntity> viewmodel)
    {
        Argument.IsNotNull(dialog);
        Argument.IsNotNull(viewmodel);

        if (dialog is not Window window)
            return;

        try
        {
            TrySetXamlRoot(window);

            if (CultureInfo.GetCultureInfo(_localSettings.Language).TextInfo.IsRightToLeft)
                window.FlowDirection = FlowDirection.RightToLeft;

            window.ViewModel = viewmodel;

            window.PrimaryButtonCommand = viewmodel.SubmitCommand;
            window.SecondaryButtonCommand = viewmodel.CancelCommand;
            window.CloseButtonCommand = viewmodel.CancelCommand;

            ApplyDialogButtonStyles(window);

            await InitializeAndOpenDialogAsync(window, viewmodel);
        }
        catch (Exception ex) when (LogDialogCreationFailure(ex))
        {
            throw;
        }
    }

    /// <summary>
    /// Sets the dialog's XamlRoot from the main window content, logging (without throwing) if unavailable.
    /// </summary>
    private void TrySetXamlRoot(Window window)
    {
        if (Application.MainWindow is null || Application.MainWindow.Content is null)
            return;

        try
        {
            window.XamlRoot = Application.MainWindow.Content.XamlRoot;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to set XamlRoot for dialog");
        }
    }

    /// <summary>
    /// Applies the configured default button styles, logging (without throwing) if unavailable.
    /// </summary>
    private void ApplyDialogButtonStyles(Window window)
    {
        try
        {
            window.PrimaryButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
            window.SecondaryButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
            window.CloseButtonStyle = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources[DefaultDialogButtonStyleKey];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, ButtonStyleErrorMessage);
        }
    }

    /// <summary>
    /// Wires the Closed handler, initializes the view model and opens the dialog, detaching the
    /// handler and rethrowing if any step fails.
    /// </summary>
    private async Task InitializeAndOpenDialogAsync<TEntity>(Window window, IViewModelDialog<TEntity> viewmodel)
    {
        EventHandler? viewModelClosedHandler = null;
        viewModelClosedHandler = (sender, e) =>
        {
            if (sender is IViewModelDialog<TEntity> vm)
                vm.Closed -= viewModelClosedHandler;

            HandleViewModelClosedAsync(window).SafeFireAndForget();
        };

        viewmodel.Closed += viewModelClosedHandler;

        try
        {
            await viewmodel.InitializeAsync();
        }
        catch (Exception ex) when (LogViewModelInitializationFailure(ex))
        {
            viewmodel.Closed -= viewModelClosedHandler;
            return;
        }

        try
        {
            await OpenDialogAsync(window);
        }
        catch (Exception ex) when (LogDialogOpenFailure(ex))
        {
            viewmodel.Closed -= viewModelClosedHandler;
            throw;
        }
    }

    private bool LogDialogCreationFailure(Exception ex)
    {
        _logger.LogError(ex, "Error creating dialog");
        return false;
    }

    private bool LogViewModelInitializationFailure(Exception ex)
    {
        _logger.LogError(ex, "Error initializing viewmodel");
        return false;
    }

    private bool LogDialogOpenFailure(Exception ex)
    {
        _logger.LogError(ex, "Error opening dialog");
        return false;
    }

    private async Task<ContentDialogResult> OpenDialogAsync(Window dialog)
    {
        Argument.IsNotNull(dialog);

        // Use semaphore to prevent multiple dialogs from being opened simultaneously
        try
        {
            await _dialogSemaphore.WaitAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error acquiring dialog semaphore");
            return ContentDialogResult.None;
        }

        try
        {
            if (_activeDialog is not null)
            {
                try
                {
                    var tcs = new TaskCompletionSource<bool>();

                    // Add self-removing event handler to know when dialog is closed
                    var capturedDialog = _activeDialog;
                    TypedEventHandler<ContentDialog, ContentDialogClosedEventArgs>? handler = null;
                    handler = (s, e) =>
                    {
                        capturedDialog.Closed -= handler;
                        tcs.TrySetResult(true);
                    };
                    capturedDialog.Closed += handler;

                    // Close the active dialog
                    await capturedDialog.CloseAsync();

                    // Wait for dialog to close with timeout
                    using (var cts = new CancellationTokenSource())
                    {
                        var timeoutTask = Task.Delay(TimeSpan.FromMilliseconds(500), cts.Token);
                        var completedTask = await Task.WhenAny(tcs.Task, timeoutTask);

                        if (completedTask == timeoutTask)
                        {
                            _logger.LogTrace("Dialog close operation timed out");
                            // Force cleanup of previous dialog reference
                            _activeDialog = null;
                        }
                        else
                        {
                            // Cancel the timeout task since dialog closed successfully
                            await cts.CancelAsync();
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error closing active dialog");
                    _activeDialog = null;
                }
            }

            _activeDialog = dialog;

            try
            {
                // Add timeout to dialog show operation
                var showTask = dialog.ShowAsync().AsTask();
                using (var cts = new CancellationTokenSource())
                {
                    var timeoutTask = Task.Delay(TimeSpan.FromSeconds(10), cts.Token);
                    var completedTask = await Task.WhenAny(showTask, timeoutTask);

                    if (completedTask == timeoutTask)
                    {
                        _logger.LogTrace("Dialog show operation timed out");
                        return ContentDialogResult.None;
                    }

                    // Cancel the timeout task since dialog completed successfully
                    await cts.CancelAsync();
                    return await showTask;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error showing dialog");
                return ContentDialogResult.None;
            }
            finally
            {
                // Clear the active dialog reference after the dialog has been dismissed.
                // ContentDialog.Hide() does NOT raise the Closed event, so we must
                // manually clear this to prevent the next dialog from trying to close
                // an already-dismissed dialog and hitting the 500ms timeout.
                _activeDialog = null;
            }
        }
        finally
        {
            // The semaphore was always acquired above: if WaitAsync had thrown, this method would
            // have returned before reaching this point, so it is safe to release unconditionally.
            try
            {
                _dialogSemaphore.Release();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error releasing dialog semaphore");
            }
        }
    }

    /// <summary>
    /// Handles the dialog Submitted event. Invokes the caller's submitted callback
    /// and logs any exception.
    /// </summary>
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
            _logger.LogError(ex, "Submit callback failed for {WindowType}/{ViewModelType}", windowTypeName, viewModelTypeName);
        }
    }

    /// <summary>
    /// Handles the dialog Cancelled event. Invokes the caller's cancelled callback
    /// and logs any exception.
    /// </summary>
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
            _logger.LogError(ex, "Cancel callback failed for {WindowType}/{ViewModelType}", windowTypeName, viewModelTypeName);
        }
    }

    /// <summary>
    /// Handles the dialog Closed event. Invokes the caller's closed callback
    /// and logs any exception. The scope has already been disposed by the
    /// synchronous Closed handler.
    /// </summary>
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
            _logger.LogError(ex, "Close callback failed for {WindowType}/{ViewModelType}", windowTypeName, viewModelTypeName);
        }
    }

    /// <summary>
    /// Handles the ViewModel Closed event by closing the dialog window.
    /// </summary>
    private async Task HandleViewModelClosedAsync(Window window)
    {
        try
        {
            await window.CloseAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in viewmodel closed handler");
        }
    }

    // Implement IDisposable to clean up resources
    private bool _disposed = false;

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                // Dispose managed resources
                _dialogSemaphore.Dispose();

                // Close any active dialog
                if (_activeDialog != null)
                {
                    try
                    {
                        // Synchronous close during disposal — async context not available
                        _activeDialog.Hide(); // Window.CloseAsync only hides the dialog and returns a completed task; Hide is its synchronous equivalent
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error closing dialog during disposal");
                    }
                    _activeDialog = null;
                }
            }

            _disposed = true;
        }
    }

    ~DialogService()
    {
        Dispose(false);
    }
}


