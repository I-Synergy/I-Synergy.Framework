using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.Commands;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace ISynergy.Framework.UI.Services.Base;

/// <summary>
/// Abstract base class for platform-specific NavigationService implementations.
/// Contains all shared navigation logic and defines abstract methods for
/// platform-specific window/frame access, view creation, and UI threading operations.
/// </summary>
/// <seealso cref="INavigationService" />
public abstract class BaseNavigationService : INavigationService, IDisposable
{
    /// <summary>
    /// The exception handler service for handling exceptions during navigation.
    /// </summary>
    protected readonly IExceptionHandlerService _exceptionHandlerService;

    /// <summary>
    /// The common services for accessing shared application services.
    /// </summary>
    protected readonly ICommonServices _commonServices;

    /// <summary>
    /// The local settings for accessing application-specific settings.
    /// </summary>
    protected readonly ILocalSettings _localSettings;

    /// <summary>
    /// The logger for diagnostic output.
    /// </summary>
    protected readonly ILogger _logger;

    /// <summary>
    /// The service scope factory for creating independent child scopes.
    /// </summary>
    protected readonly IServiceScopeFactory _serviceScopeFactory;

    /// <summary>
    /// Backs the stack changed event field.
    /// Made protected to allow WPF subclass to clear on modal navigation (preserving existing behavior).
    /// </summary>
    protected EventHandler? _backStackChanged;

    /// <summary>
    /// A navigation frame binds a ViewModel to its owning child scope.
    /// When the frame is evicted, the scope is disposed, which cascades
    /// to the ViewModel and all scoped dependencies resolved within that frame.
    /// </summary>
    protected class NavigationFrame : IDisposable
    {
        public IServiceScope Scope { get; init; } = null!;
        public Type ViewModelType { get; init; } = null!;
        public object? Parameter { get; set; }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
                Scope.Dispose();
        }
    }

    /// <summary>
    /// Navigation backstack. Each entry holds a child scope that owns
    /// exactly one ViewModel instance (registered as scoped).
    /// </summary>
    protected Stack<NavigationFrame> _backStack = new Stack<NavigationFrame>();

    /// <summary>
    /// The frame currently displayed in the navigation host.
    /// </summary>
    protected NavigationFrame? _currentFrame;

    /// <summary>
    /// Maximum size for the backstack before disposing oldest entries.
    /// </summary>
    private const int MaxBackstackSize = 10;

    private bool _isDisposed;

    /// <summary>
    /// Scope that owns the current modal ViewModel. Replaced on each modal navigation, disposed on service disposal.
    /// </summary>
    protected IServiceScope? _modalScope;

    /// <summary>
    /// Gets a value indicating whether this instance can go back.
    /// </summary>
    /// <value><c>true</c> if this instance can go back; otherwise, <c>false</c>.</value>
    public virtual bool CanGoBack => _backStack.Count > 0;

    /// <summary>
    /// Gets the type of the view model the navigation host currently shows.
    /// </summary>
    public virtual Type? CurrentViewModelType => _currentFrame?.ViewModelType;

    #region Abstract Platform-Specific Methods

    /// <summary>
    /// Gets the navigation Frame from the current window's visual tree.
    /// </summary>
    /// <returns>The platform-specific Frame object, or null if not available.</returns>
    protected abstract object? GetNavigationFrame();

    /// <summary>
    /// Gets the current content of the specified navigation frame.
    /// </summary>
    /// <param name="frame">The platform-specific Frame object.</param>
    /// <returns>The current frame content as an object, or null.</returns>
    protected abstract object? GetFrameContent(object frame);

    /// <summary>
    /// Sets the content of the specified navigation frame.
    /// </summary>
    /// <param name="frame">The platform-specific Frame object.</param>
    /// <param name="page">The view to set as frame content.</param>
    protected abstract void SetFrameContent(object frame, IView page);

    /// <summary>
    /// Detaches a view that is leaving a navigation frame from its view model, before the frame's
    /// scope (which owns the view model) is disposed.
    /// </summary>
    /// <remarks>
    /// Hosts that reuse view instances (singleton views) must override this and clear the view's
    /// binding context or data context. Two-way bindings that are still attached would otherwise
    /// write into the view model after it has been disposed. The default implementation does nothing.
    /// </remarks>
    /// <param name="view">The view that is leaving the frame.</param>
    protected virtual void DetachFrameView(IView view)
    {
    }

    /// <summary>
    /// Gets the main window content directly (used for modal navigation).
    /// </summary>
    /// <returns>The current window content as an object, or null.</returns>
    protected abstract object? GetWindowContent();

    /// <summary>
    /// Sets the main window content directly (used for modal navigation).
    /// </summary>
    /// <param name="page">The view to set as window content.</param>
    protected abstract void SetWindowContent(IView page);

    /// <summary>
    /// Creates an <see cref="IView"/> instance for the specified ViewModel type,
    /// optionally associating an existing ViewModel instance and navigation parameter.
    /// </summary>
    /// <param name="serviceProvider"></param>
    /// <param name="viewModelType">The type of the ViewModel to create a view for.</param>
    /// <param name="viewModel">An existing ViewModel instance, or null to resolve from DI.</param>
    /// <param name="parameter">An optional navigation parameter.</param>
    /// <returns>The created <see cref="IView"/> instance.</returns>
    protected abstract IView CreateView(IServiceProvider serviceProvider, Type viewModelType, IViewModel? viewModel, object? parameter);

    /// <summary>
    /// Subscribes to the platform-specific Loaded event (if not already loaded)
    /// and returns a task that completes when the view is loaded or the timeout expires.
    /// Must be called before ViewModel initialization to ensure the subscription
    /// is in place before any InitializeAsync-triggered loading occurs.
    /// </summary>
    /// <param name="view">The view to monitor.</param>
    /// <param name="timeoutMs">The timeout in milliseconds.</param>
    /// <returns>A task that completes when the view is loaded or the timeout expires.</returns>
    protected abstract Task MonitorViewLoadAsync(IView view, int timeoutMs = 500);

    /// <summary>
    /// Dispatches the specified action on the UI thread.
    /// </summary>
    /// <param name="action">The action to dispatch.</param>
    protected abstract void DispatchOnUIThread(Action action);

    #endregion

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseNavigationService"/> class.
    /// </summary>
    /// <param name="exceptionHandlerService">The exception handler service.</param>
    /// <param name="commonServices">The common services.</param>
    /// <param name="localSettings"></param>
    /// <param name="serviceScopeFactory">The service scope factory for creating child scopes.</param>
    /// <param name="logger">The logger.</param>
    /// <exception cref="ArgumentNullException">Thrown when any parameter is null.</exception>
    protected BaseNavigationService(
        IExceptionHandlerService exceptionHandlerService,
        ICommonServices commonServices,
        ILocalSettings localSettings,
        IServiceScopeFactory serviceScopeFactory,
        ILogger logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _logger.LogTrace("BaseNavigationService instance created with ID: {InstanceId}", Guid.NewGuid());

        _exceptionHandlerService = exceptionHandlerService ?? throw new ArgumentNullException(nameof(exceptionHandlerService));
        _commonServices = commonServices ?? throw new ArgumentNullException(nameof(commonServices));
        _localSettings = localSettings ?? throw new ArgumentNullException(nameof(localSettings));
        _serviceScopeFactory = serviceScopeFactory ?? throw new ArgumentNullException(nameof(serviceScopeFactory));
    }

    #endregion

    #region BackStack Event

    public event EventHandler? BackStackChanged
    {
        add
        {
            // Only add if not already subscribed
            if (_backStackChanged is null || !_backStackChanged.GetInvocationList().Contains(value))
                _backStackChanged += value;
        }
        remove
        {
            _backStackChanged -= value;
        }
    }

    /// <summary>
    /// Handles the <see cref="E:BackStackChanged" /> event.
    /// </summary>
    /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
    public virtual void OnBackStackChanged(EventArgs e)
    {
        var handlers = _backStackChanged?.GetInvocationList();
        if (handlers is null)
            return;

        // Collect all dead handlers first so we don't modify
        // the delegate while iterating over its invocation list.
        EventHandler? deadHandlers = null;

        foreach (var handler in handlers.Cast<EventHandler>())
        {
            try
            {
                handler(this, e);
            }
            catch (ObjectDisposedException)
            {
                deadHandlers += handler;
            }
        }

        // Remove any dead subscribers in batch after iteration
        if (deadHandlers is not null)
        {
            foreach (var dead in deadHandlers.GetInvocationList().Cast<EventHandler>())
            {
                _backStackChanged -= dead;
            }
        }
    }

    #endregion

    #region ViewModel Lifecycle Helpers

    /// <summary>
    /// Safely calls OnNavigatedTo with exception handling.
    /// </summary>
    protected void SafeOnNavigatedTo(IViewModel viewModel)
    {
        try
        {
            viewModel.OnNavigatedTo();
        }
        catch (Exception ex)
        {
            _exceptionHandlerService.HandleException(ex);
        }
    }

    /// <summary>
    /// Safely calls OnNavigatedFrom with exception handling.
    /// </summary>
    protected void SafeOnNavigatedFrom(IViewModel viewModel)
    {
        try
        {
            viewModel.OnNavigatedFrom();
        }
        catch (Exception ex)
        {
            _exceptionHandlerService.HandleException(ex);
        }
    }

    #endregion

    #region Navigation Helpers

    /// <summary>
    /// Handles the current navigation frame before navigating away.
    /// <list type="bullet">
    /// <item><description>Forward navigation: pushes the current frame onto the backstack, trims if over capacity.</description></item>
    /// <item><description>Back navigation: disposes the current frame (scope + ViewModel + scoped dependencies).</description></item>
    /// </list>
    /// </summary>
    // The ViewModel is resolved from the frame's scope, so the application instantiates it and the
    // trimmer preserves its command properties.
    protected virtual void HandleCurrentFrame(bool backNavigation)
    {
        if (_currentFrame is null)
            return;

        // Notify the current ViewModel it's being navigated away from
        if (_currentFrame.Scope.ServiceProvider.GetService(_currentFrame.ViewModelType) is IViewModel currentViewModel)
        {
            currentViewModel.CancelAllCommands();
            SafeOnNavigatedFrom(currentViewModel);
            currentViewModel.Cleanup(isClosing: false);
        }

        if (!backNavigation)
        {
            // Store the current frame on the backstack
            _backStack.Push(_currentFrame);
            OnBackStackChanged(EventArgs.Empty);

            // Trim backstack if over capacity — dispose oldest frames
            while (_backStack.Count > MaxBackstackSize)
            {
                var oldest = _backStack.ToArray()[^1];
                _backStack = new Stack<NavigationFrame>(_backStack.Where(f => f != oldest).Reverse());
                try { oldest.Dispose(); }
                catch (Exception ex) { _logger.LogError(ex, "Error disposing oldest backstack frame"); }
            }
        }
        else
        {
            // Back navigation: the current frame is being permanently evicted. Its view is still bound to
            // the view model that the frame's scope is about to dispose, so detach it first.
            DetachDisplayedView();

            try { _currentFrame.Dispose(); }
            catch (Exception ex) { _logger.LogError(ex, "Error disposing frame during back navigation"); }
        }

        _currentFrame = null;
    }

    /// <summary>
    /// Detaches the view currently shown in the navigation frame from its view model.
    /// </summary>
    private void DetachDisplayedView()
    {
        if (GetNavigationFrame() is { } host && GetFrameContent(host) is IView displayed)
            DetachFrameView(displayed);
    }

    /// <summary>
    /// Common logic for initializing a view and its ViewModel.
    /// Resolves M-02: actually called from navigation paths instead of being dead code.
    /// When the ViewModel is already initialized, still calls SafeOnNavigatedTo
    /// to preserve the original behavior of notifying the ViewModel on every navigation.
    /// </summary>
    protected virtual async Task InitializeViewAndViewModel(IView page, bool backNavigation)
    {
        // Each initialization of a view takes a new ticket for that view. A continuation left over from an
        // earlier initialization of the same view (still waiting for its load) is superseded by this one.
        // Initializations of other views do not supersede it.
        var ticket = new object();
        _viewInitializationTickets.AddOrUpdate(page, ticket);

        var viewModel = page.ViewModel;
        if (viewModel is null)
            return;

        if (viewModel.IsInitialized)
        {
            // ViewModel already initialized, still notify it's being navigated to
            SafeOnNavigatedTo(viewModel);
            return;
        }

        // Wait for the view to finish loading before initializing the ViewModel.
        // This ensures InitializeAsync runs on the UI thread, avoiding
        // COMExceptions from data-bound ObservableCollection changes.
        await MonitorViewLoadAsync(page);

        // While the load was pending the view may have been detached from its view model (DetachFrameView
        // on back navigation), bound to another view model by a later navigation, or its view model may
        // have been disposed with its scope. None of these may be initialized or notified.
        if (!_viewInitializationTickets.TryGetValue(page, out var currentTicket)
            || !ReferenceEquals(currentTicket, ticket)
            || !ReferenceEquals(page.ViewModel, viewModel)
            || viewModel.IsDisposed)
            return;

        await viewModel.InitializeAsync();

        viewModel.OnNavigatedTo();
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<IView, object> _viewInitializationTickets = new();

    #endregion

    /// <summary>
    /// Searches the backstack for a frame whose ViewModel type matches <typeparamref name="TViewModel"/>.
    /// If found, the frame is removed from the backstack and returned.
    /// The ViewModel is already cached in the frame's scope (scoped registration).
    /// </summary>
    protected virtual bool TryRemoveFromBackStack<TViewModel>([NotNullWhen(true)] out NavigationFrame? frame)
        where TViewModel : class, IViewModel
    {
        var match = _backStack.FirstOrDefault(f => f.ViewModelType == typeof(TViewModel));
        if (match is not null)
        {
            _backStack = new Stack<NavigationFrame>(_backStack.Where(f => f != match).Reverse());
            frame = match;
            return true;
        }

        frame = null;
        return false;
    }

    #region Back Navigation

    /// <summary>
    /// Goes back to the previous ViewModel in the navigation stack.
    /// </summary>
    public virtual async Task GoBackAsync()
    {
        if (!CanGoBack)
            return;

        // Dispose the current frame — ViewModel + scoped dependencies disposed
        HandleCurrentFrame(backNavigation: true);

        // Pop the previous frame from the backstack
        var previousFrame = _backStack.Pop();
        _currentFrame = previousFrame;

        if (!CanGoBack)
            OnBackStackChanged(EventArgs.Empty);

        // ViewModel is cached in the frame's scope; force reinitialization
        var viewModel = (IViewModel)previousFrame.Scope.ServiceProvider.GetRequiredService(previousFrame.ViewModelType);
        viewModel.IsInitialized = false;

        // Show the previous frame
        var frame = GetNavigationFrame();
        if (frame is not null)
        {
            var page = CreateView(previousFrame.Scope.ServiceProvider, previousFrame.ViewModelType, viewModel, previousFrame.Parameter);
            SetFrameContent(frame, page);
            await InitializeViewAndViewModel(page, backNavigation: true);
        }
    }

    /// <summary>
    /// Cleans up ViewModels in the backstack.
    /// </summary>
    public virtual Task CleanBackStackAsync(bool suppressEvent = false)
    {
        foreach (var frame in _backStack)
        {
            try { frame.Dispose(); }
            catch (Exception ex) { _logger.LogError(ex, "Error disposing backstack frame during cleanup"); }
        }

        _backStack.Clear();

        if (!suppressEvent)
        {
            try
            {
                OnBackStackChanged(EventArgs.Empty);
            }
            catch (ObjectDisposedException)
            {
                _backStackChanged = null;
            }
        }

        return Task.CompletedTask;
    }

    #endregion

    #region Navigation

    /// <summary>
    /// Navigates to a specified ViewModel as an asynchronous operation.
    /// </summary>
    public virtual Task NavigateAsync<TViewModel>(object? parameter = null, bool backNavigation = false)
        where TViewModel : class, IViewModel =>
        NavigateAsync(default(TViewModel)!, parameter, backNavigation);

    /// <summary>
    /// Navigates to a specified ViewModel as an asynchronous operation.
    /// </summary>
    public virtual async Task NavigateAsync<TViewModel>(TViewModel viewModel, object? parameter = null, bool backNavigation = false)
        where TViewModel : class, IViewModel
    {
        var hostFrame = GetNavigationFrame();
        if (hostFrame is null)
            return;

        // Check if the requested type is already displayed
        if (_currentFrame is not null && _currentFrame.ViewModelType == typeof(TViewModel) && viewModel is null)
        {
            var currentVm = _currentFrame.Scope.ServiceProvider.GetRequiredService<TViewModel>();
            if (parameter is not null)
                currentVm.Parameter = parameter;
            SafeOnNavigatedTo(currentVm);
            return;
        }

        var newFrame = CreateOrReuseFrame<TViewModel>(viewModel, parameter);
        var resolvedVm = ActivateFrame<TViewModel>(newFrame, parameter, backNavigation);

        var page = CreateView(newFrame.Scope.ServiceProvider, typeof(TViewModel), resolvedVm, parameter);
        SetFrameContent(hostFrame, page);
        await InitializeViewAndViewModel(page, backNavigation);
    }

    /// <summary>
    /// Navigates to a specified ViewModel with a specified view type.
    /// </summary>
    public virtual Task NavigateAsync<TViewModel, TView>(object? parameter = null, bool backNavigation = false)
        where TViewModel : class, IViewModel
        where TView : IView =>
        NavigateAsync<TViewModel, TView>(default!, parameter, backNavigation);

    /// <summary>
    /// Navigates to a specified ViewModel with a specified view type.
    /// </summary>
    public virtual async Task NavigateAsync<TViewModel, TView>(TViewModel viewModel, object? parameter = null, bool backNavigation = false)
        where TViewModel : class, IViewModel
        where TView : IView
    {
        using var viewScope = _serviceScopeFactory.CreateScope();

        var hostFrame = GetNavigationFrame();
        if (hostFrame is null || viewScope.ServiceProvider.GetRequiredService(typeof(TView)) is not IView page)
            return;

        var newFrame = CreateOrReuseFrame<TViewModel>(viewModel, parameter);
        var resolvedVm = ActivateFrame<TViewModel>(newFrame, parameter, backNavigation);

        page.ViewModel = resolvedVm;
        SetFrameContent(hostFrame, page);
        await InitializeViewAndViewModel(page, backNavigation);
    }

    /// <summary>
    /// Reuses a back-stack frame when possible; otherwise creates a fresh child scope and
    /// resolves the ViewModel from it.
    /// </summary>
    private NavigationFrame CreateOrReuseFrame<TViewModel>(TViewModel? viewModel, object? parameter)
        where TViewModel : class, IViewModel
    {
        if (viewModel is null && TryRemoveFromBackStack<TViewModel>(out var backStackFrame))
        {
            // Reuse existing frame from backstack (ViewModel cached in its scope)
            backStackFrame.Parameter = parameter;
            return backStackFrame;
        }

        // Create a fresh child scope and resolve the ViewModel from it
        var scope = _serviceScopeFactory.CreateScope();
        scope.ServiceProvider.GetRequiredService<TViewModel>();
        return new NavigationFrame { Scope = scope, ViewModelType = typeof(TViewModel), Parameter = parameter };
    }

    /// <summary>
    /// Evicts the current frame and activates the new one, returning its resolved ViewModel.
    /// </summary>
    private TViewModel ActivateFrame<TViewModel>(NavigationFrame newFrame, object? parameter, bool backNavigation)
        where TViewModel : class, IViewModel
    {
        if (parameter is not null)
            newFrame.Parameter = parameter;

        // Evict the current frame (push to backstack for forward nav, dispose for back nav)
        HandleCurrentFrame(backNavigation);

        // Activate the new frame
        _currentFrame = newFrame;
        var resolvedVm = newFrame.Scope.ServiceProvider.GetRequiredService<TViewModel>();
        if (parameter is not null)
            resolvedVm.Parameter = parameter;

        return resolvedVm;
    }

    #endregion

    #region Modal Navigation

    /// <summary>
    /// When overridden in a derived class, indicates that the backstack changed event
    /// handlers should be cleared before modal navigation.
    /// WPF overrides to return <c>true</c> to preserve existing behavior.
    /// </summary>
    protected virtual bool ClearBackStackOnModalNavigation => false;

    /// <summary>
    /// Navigates modally to a specified ViewModel.
    /// </summary>
    public virtual async Task NavigateModalAsync<TViewModel>(object? parameter = null)
        where TViewModel : class, IViewModel
    {
        // WPF clears backstack handlers before modal navigation
        if (ClearBackStackOnModalNavigation)
            _backStackChanged = null;

        // Try to see if we already have an instance of this ViewModel
        IViewModel? existingViewModel = null;
        TViewModel viewModel;

        if (GetWindowContent() is IView originalView)
            existingViewModel = originalView.ViewModel;

        // Reuse existing ViewModel if it matches the requested type
        if (existingViewModel is TViewModel existingVm)
        {
            viewModel = existingVm;
        }
        else
        {
            _modalScope?.Dispose();
            _modalScope = _serviceScopeFactory.CreateScope();
            viewModel = _modalScope.ServiceProvider.GetRequiredService<TViewModel>();
        }

        _modalScope ??= _serviceScopeFactory.CreateScope();

        if (parameter is not null)
            viewModel.Parameter = parameter;

        if (CreateView(_modalScope.ServiceProvider, typeof(TViewModel), viewModel, parameter) is { } page)
        {
            page.ViewModel = viewModel;
            SetWindowContent(page);

            // Initialize the ViewModel if needed
            await InitializeViewAndViewModel(page, backNavigation: false);
        }
        else
        {
            throw new InvalidOperationException($"Could not resolve view for ViewModel type {typeof(TViewModel).Name}");
        }
    }

    #endregion

    #region IDisposable

    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases the current frame, the back-stack and the modal scope owned by this service.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release managed resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (_isDisposed)
            return;

        _isDisposed = true;

        if (!disposing)
            return;

        // Dispose the current frame (scope + ViewModel + scoped dependencies)
        try { _currentFrame?.Dispose(); }
        catch (Exception ex) { _logger.LogError(ex, "Error disposing current frame during shutdown"); }
        _currentFrame = null;

        // Dispose all backstack frames
        foreach (var frame in _backStack)
        {
            try { frame.Dispose(); }
            catch (Exception ex) { _logger.LogError(ex, "Error disposing backstack frame during shutdown"); }
        }

        _backStack.Clear();
        _backStackChanged = null;

        try { _modalScope?.Dispose(); }
        catch (Exception ex) { _logger.LogError(ex, "Error disposing modal scope during shutdown"); }
        _modalScope = null;

    }

    #endregion
}
