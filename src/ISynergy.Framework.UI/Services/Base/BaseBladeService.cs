using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Enumerations;
using ISynergy.Framework.Mvvm.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.UI.Services.Base;

/// <summary>
/// Base class for blade services. Handles scope creation, callback wiring,
/// blade lifecycle, and scope disposal. Platform-specific subclasses provide
/// view type resolution.
/// </summary>
public abstract class BaseBladeService : IBladeService
{
    private readonly IServiceScopeFactory _scopeFactory;

    // Per blade view model: the state of its current open.
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<IViewModelBlade, BladeOpen> _bladeOpens = new();

    // Per view: the ticket of its latest open. An earlier open of the same view is superseded.
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<IView, object> _viewOpenTickets = new();

    private readonly IExceptionHandlerService _exceptionHandlerService;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseBladeService"/> class.
    /// </summary>
    protected BaseBladeService(
        IServiceScopeFactory scopeFactory,
        IExceptionHandlerService exceptionHandlerService,
        ILogger logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _exceptionHandlerService = exceptionHandlerService ?? throw new ArgumentNullException(nameof(exceptionHandlerService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task OpenBladeAsync<TBladeViewModel, TEntity>(
        IViewModelBladeView owner,
        TEntity entity,
        Func<TEntity, Task>? submittedEventHandler = null,
        Func<Task>? cancelledEventHandler = null,
        Func<Task>? closedEventHandler = null,
        Action<TBladeViewModel>? initialization = null,
        BladeHostTargets hostTarget = BladeHostTargets.Shell)
        where TBladeViewModel : IViewModelBlade<TEntity>
    {
        await OpenBladeInternalAsync(owner, entity, submittedEventHandler, cancelledEventHandler, closedEventHandler, initialization, hostTarget);
    }

    /// <inheritdoc />
    public async Task OpenBladeAsync<TBladeViewModel, TEntity>(
        IViewModelBladeView owner,
        Func<TEntity, Task>? submittedEventHandler = null,
        Func<Task>? cancelledEventHandler = null,
        Func<Task>? closedEventHandler = null,
        Action<TBladeViewModel>? initialization = null,
        BladeHostTargets hostTarget = BladeHostTargets.Shell)
        where TBladeViewModel : IViewModelBlade<TEntity>
    {
        await OpenBladeInternalAsync<TBladeViewModel, TEntity>(owner, default, submittedEventHandler, cancelledEventHandler, closedEventHandler, initialization, hostTarget);
    }

    private async Task OpenBladeInternalAsync<TBladeViewModel, TEntity>(
        IViewModelBladeView owner,
        TEntity? entity,
        Func<TEntity, Task>? submittedEventHandler,
        Func<Task>? cancelledEventHandler,
        Func<Task>? closedEventHandler,
        Action<TBladeViewModel>? initialization,
        BladeHostTargets hostTarget = BladeHostTargets.Shell)
        where TBladeViewModel : IViewModelBlade<TEntity>
    {
        var scope = _scopeFactory.CreateScope();
        try
        {
            if (scope.ServiceProvider.GetRequiredService(typeof(TBladeViewModel)) is not IViewModelBlade<TEntity> bladeVm)
            {
                scope.Dispose();
                return;
            }

            // Let caller configure the ViewModel (SetItems, etc.)
            initialization?.Invoke((TBladeViewModel)bladeVm);

            // Set the entity if provided
            if (entity is not null)
                bladeVm.SetSelectedItem(entity);

            // Wire up callbacks
            WireBladeCallbacks(bladeVm, typeof(TBladeViewModel).Name, submittedEventHandler, cancelledEventHandler);

            // Platform-specific view resolution and blade setup.
            // The scope's ServiceProvider is passed so the view can be resolved
            // from the SAME scope as the ViewModel.
            var open = BeginBladeOpen(bladeVm);
            try
            {
                await SetupAndOpenBladeAsync(ResolveBladeHost(owner, hostTarget), bladeVm, scope.ServiceProvider);
            }
            finally
            {
                EndBladeOpen(bladeVm, open);
            }

            // The blade was closed while it was opening, or a later open of the same view replaced it, so
            // nothing is shown. Release the scope; report the close only when the blade really was closed.
            if (open.Closed || !open.Shown)
            {
                if (open.Closed && closedEventHandler is not null)
                    _ = HandleBladeClosedAsync(closedEventHandler, typeof(TBladeViewModel).Name).SafeFireAndForget();

                DisposeBladeScope(scope, typeof(TBladeViewModel).Name);
                return;
            }

            // Scope cleanup when the blade closes. Registered AFTER the owner has wired its own
            // Closed handler (PrepareOwnerForBlade), so the blade is removed from the owner's
            // collection before its scope — and therefore its view model — is disposed.
            RegisterScopeCleanup(bladeVm, scope, typeof(TBladeViewModel).Name, closedEventHandler);
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Wires the caller's Submitted and Cancelled callbacks to the blade view model. Each callback runs on its event and logs its failures.
    /// </summary>
    private void WireBladeCallbacks<TEntity>(
        IViewModelBlade<TEntity> bladeVm,
        string viewModelTypeName,
        Func<TEntity, Task>? submittedEventHandler,
        Func<Task>? cancelledEventHandler)
    {
        if (submittedEventHandler is not null)
        {
            bladeVm.Submitted += (_, args) =>
                HandleBladeSubmittedAsync(args.Result, submittedEventHandler, viewModelTypeName).SafeFireAndForget();
        }

        if (cancelledEventHandler is not null)
        {
            bladeVm.Cancelled += (_, _) =>
                _ = HandleBladeCancelledAsync(cancelledEventHandler, viewModelTypeName).SafeFireAndForget();
        }
    }

    /// <summary>
    /// Disposes the blade's scope when the blade closes: first the caller's Closed callback is reported, then the scope is released.
    /// </summary>
    private void RegisterScopeCleanup(
        IViewModelBlade bladeVm,
        IServiceScope scope,
        string viewModelTypeName,
        Func<Task>? closedEventHandler)
    {
        bladeVm.Closed += (_, _) =>
        {
            try
            {
                if (closedEventHandler is not null)
                    _ = HandleBladeClosedAsync(closedEventHandler, viewModelTypeName).SafeFireAndForget();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Blade close callback failed for {ViewModelType}", viewModelTypeName);
            }
            finally
            {
                DisposeBladeScope(scope, viewModelTypeName);
            }
        };
    }

    /// <summary>
    /// Disposes a blade scope. A failure is logged and does not propagate.
    /// </summary>
    private void DisposeBladeScope(IServiceScope scope, string viewModelTypeName)
    {
        try
        {
            scope.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Blade scope disposal failed for {ViewModelType}", viewModelTypeName);
        }
    }

    /// <summary>
    /// Resolves the view type for a blade ViewModel. Platforms return their own selection
    /// view types and otherwise fall back to the reflection-based naming convention.
    /// </summary>
    protected abstract Type? ResolveViewType(IViewModel bladeVm);

    /// <summary>
    /// Resolves the view from <paramref name="serviceProvider"/> (same scope as the ViewModel),
    /// monitors load, initializes the ViewModel, and adds the blade to the owner.
    /// </summary>
    protected virtual async Task SetupAndOpenBladeAsync(IViewModelBladeView owner, IViewModelBlade bladeVm, IServiceProvider serviceProvider)
    {
        var viewType = ResolveViewType(bladeVm);

        if (viewType is null || serviceProvider.GetRequiredService(viewType) is not IView view)
            throw new InvalidOperationException($"Cannot resolve view for blade: {bladeVm.GetType().Name}");

        view.ViewModel = bladeVm;

        PrepareOwnerForBlade(owner, bladeVm);

        var ticket = BeginViewOpen(view);

        // Wait for the view to finish loading. The blade may be closed, or the view reopened, while it waits.
        await MonitorViewLoadAsync(view);

        if (!IsCurrentBladeOpen(view, bladeVm, ticket))
            return;

        // Only a blade that is still open is initialized, notified and shown.
        if (!bladeVm.IsInitialized)
            await bladeVm.InitializeAsync();

        if (!IsCurrentBladeOpen(view, bladeVm, ticket))
            return;

        SafeOnNavigatedTo(bladeVm);
        ShowBlade(owner, bladeVm, view);
    }

    /// <summary>
    /// Starts tracking one open of a blade view model. The returned state records whether the blade was
    /// closed before it was shown.
    /// </summary>
    private BladeOpen BeginBladeOpen(IViewModelBlade bladeVm)
    {
        var open = new BladeOpen();
        open.Handler = (_, _) => open.Closed = true;
        bladeVm.Closed += open.Handler;
        _bladeOpens.AddOrUpdate(bladeVm, open);
        return open;
    }

    /// <summary>
    /// Stops tracking an open of a blade view model. A later open of the same blade keeps its own state.
    /// </summary>
    private void EndBladeOpen(IViewModelBlade bladeVm, BladeOpen open)
    {
        bladeVm.Closed -= open.Handler;

        if (_bladeOpens.TryGetValue(bladeVm, out var current) && ReferenceEquals(current, open))
            _bladeOpens.Remove(bladeVm);
    }

    /// <summary>
    /// Starts a new open of a view. An earlier open of the same view (a singleton view reopened while its
    /// previous load is pending) is superseded by the ticket returned here.
    /// </summary>
    protected object BeginViewOpen(IView view)
    {
        var ticket = new object();
        _viewOpenTickets.AddOrUpdate(view, ticket);
        return ticket;
    }

    /// <summary>
    /// Returns <c>true</c> when the blade opened by <paramref name="ticket"/> may still be initialized and shown:
    /// the view has not been reopened, the blade has not been closed, and the view still shows this blade.
    /// Only the same view and the same blade are considered, so other blades are not affected.
    /// </summary>
    protected bool IsCurrentBladeOpen(IView view, IViewModelBlade bladeVm, object ticket)
    {
        return _viewOpenTickets.TryGetValue(view, out var current)
            && ReferenceEquals(current, ticket)
            && !IsBladeClosed(bladeVm)
            && ReferenceEquals(view.ViewModel, bladeVm)
            && !bladeVm.IsDisposed;
    }

    /// <summary>
    /// Returns <c>true</c> when the blade was closed during its current open.
    /// </summary>
    protected bool IsBladeClosed(IViewModelBlade bladeVm) =>
        _bladeOpens.TryGetValue(bladeVm, out var open) && open.Closed;

    /// <summary>
    /// Records that the blade is shown, so the open is complete and the scope is kept for the blade's lifetime.
    /// </summary>
    protected void MarkBladeShown(IViewModelBlade bladeVm)
    {
        if (_bladeOpens.TryGetValue(bladeVm, out var open))
            open.Shown = true;
    }

    /// <summary>
    /// Adds the blade view to the owner and records that the blade is shown.
    /// </summary>
    protected void ShowBlade(IViewModelBladeView owner, IViewModelBlade bladeVm, IView view)
    {
        AddBladeToOwner(owner, view);
        MarkBladeShown(bladeVm);
    }

    private sealed class BladeOpen
    {
        public bool Closed { get; set; }

        public bool Shown { get; set; }

        public EventHandler? Handler { get; set; }
    }

    /// <summary>
    /// Platform-specific view load monitoring. Default implementation waits for
    /// the view's Loaded event with a timeout.
    /// </summary>
    protected abstract Task MonitorViewLoadAsync(IView view, int timeoutMs = 500);

    /// <inheritdoc />
    public void RemoveBlade(IViewModelBladeView owner, IViewModel viewmodel)
    {
        if (viewmodel is not IViewModelBlade bladeVm)
            return;

        SafeOnNavigatedFrom(viewmodel);

        if (owner.Blades is null)
            return;

        var bladeToRemove = owner.Blades
            .FirstOrDefault(q => q.ViewModel == bladeVm && ((IViewModelBlade)q.ViewModel).Owner == bladeVm.Owner);

        if (bladeToRemove is not null)
        {
            // Detach the (possibly singleton) view from the view model before the owner drops it:
            // the blade's DI scope disposes that view model right after, and a queued binding
            // update must not land on a disposed instance.
            DetachBladeView(bladeToRemove);
        }

        if (bladeToRemove is not null && owner.Blades.Remove(bladeToRemove))
            UpdateOwnerAfterBladeRemoved(owner);
    }

    /// <summary>
    /// Restores the owner's pane state after a blade has been removed, activating the now-topmost
    /// blade or hiding the pane when none remain.
    /// </summary>
    private void UpdateOwnerAfterBladeRemoved(IViewModelBladeView owner)
    {
        if (owner.Blades is null || owner.Blades.Count < 1)
        {
            owner.IsPaneVisible = false;
            return;
        }

        if (owner.Blades[^1] is { } blade)
        {
            blade.IsEnabled = true;
            if (blade.ViewModel is IViewModel activeVm)
                SafeOnNavigatedTo(activeVm);
        }
    }

    /// <summary>
    /// Handles the blade Submitted event. Invokes the caller's submitted callback
    /// and logs any exception.
    /// </summary>
    private async Task HandleBladeSubmittedAsync<TEntity>(
        TEntity result,
        Func<TEntity, Task> submittedEventHandler,
        string viewModelTypeName)
    {
        try
        {
            await submittedEventHandler(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Blade submit callback failed for {ViewModelType}", viewModelTypeName);
        }
    }

    /// <summary>
    /// Handles the blade Cancelled event. Invokes the caller's cancelled callback
    /// and logs any exception.
    /// </summary>
    private async Task HandleBladeCancelledAsync(
        Func<Task> cancelledEventHandler,
        string viewModelTypeName)
    {
        try
        {
            await cancelledEventHandler();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Blade cancel callback failed for {ViewModelType}", viewModelTypeName);
        }
    }

    /// <summary>
    /// Handles the blade Closed event. Invokes the caller's closed callback
    /// and logs any exception. The scope has already been disposed by the
    /// synchronous <see cref="OpenBladeInternalAsync"/> handler.
    /// </summary>
    private async Task HandleBladeClosedAsync(
        Func<Task> closedEventHandler,
        string viewModelTypeName)
    {
        try
        {
            await closedEventHandler();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Blade close callback failed for {ViewModelType}", viewModelTypeName);
        }
    }

    /// <summary>
    /// Prepares the owner for a new blade: cancels running commands, sets the blade owner,
    /// and wires up the <see cref="IViewModel.Closed"/> event for auto-removal.
    /// </summary>
    // The ViewModel is resolved by the navigation container, so the application instantiates it and the
    // trimmer preserves its command properties.
    protected void PrepareOwnerForBlade(IViewModelBladeView owner, IViewModelBlade bladeVm)
    {
        if (owner is IViewModel ownerVm)
        {
            ownerVm.CancelAllCommands();
            SafeOnNavigatedFrom(ownerVm);
        }

        bladeVm.Owner = owner;

        // Auto-remove blade when its ViewModel fires Closed
        bladeVm.Closed += (sender, _) =>
        {
            try
            {
                if (sender is IViewModelBlade vm)
                    RemoveBlade(vm.Owner, vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to remove closed blade {ViewModelType}", bladeVm.GetType().Name);
            }
        };
    }

    /// <summary>
    /// Adds a blade view to the owner's blade collection, disabling existing blades.
    /// </summary>
    protected static void AddBladeToOwner(IViewModelBladeView owner, IView view)
    {
        if (owner.Blades is not null && !owner.Blades.Any(a => a.GetType().FullName!.Equals(view.GetType().FullName)))
        {
            foreach (var blade in owner.Blades.EnsureNotNull())
            {
                blade.IsEnabled = false;
            }

            // A blade view can be a reused page that was disabled while it was not the newest
            // blade; make sure it is interactive again before it is shown.
            view.IsEnabled = true;

            owner.Blades.Add(view);
        }

        owner.IsPaneVisible = true;
    }

    /// <summary>
    /// Resolves the view that actually hosts the blade.
    /// </summary>
    /// <remarks>
    /// The default keeps the caller's owner. A platform can override this to redirect blades to a
    /// shell-level host when <paramref name="hostTarget"/> is <see cref="BladeHostTargets.Shell"/>.
    /// </remarks>
    /// <param name="owner">The owner passed to <c>OpenBladeAsync</c>.</param>
    /// <param name="hostTarget">Where the blade should be rendered.</param>
    /// <returns>The view that hosts the blade.</returns>
    protected virtual IViewModelBladeView ResolveBladeHost(IViewModelBladeView owner, BladeHostTargets hostTarget) => owner;

    /// <summary>
    /// Detaches a blade view from its view model before the owner removes it.
    /// </summary>
    /// <remarks>
    /// Hosts that reuse view instances (singleton views, as in MAUI and WinUI) must override this and
    /// clear the view's data context. The blade's DI scope disposes the view model right after the
    /// view is removed, and a binding update queued in the meantime would otherwise write into the
    /// disposed instance.
    /// </remarks>
    /// <param name="view">The view that is being removed.</param>
    protected virtual void DetachBladeView(IView view)
    {
    }

    /// <summary>
    /// Safely calls <see cref="IViewModel.OnNavigatedTo"/> with exception handling.
    /// </summary>
    protected void SafeOnNavigatedTo(IViewModel viewModel)
    {
        try { viewModel.OnNavigatedTo(); }
        catch (Exception ex) { _exceptionHandlerService.HandleException(ex); }
    }

    /// <summary>
    /// Safely calls <see cref="IViewModel.OnNavigatedFrom"/> with exception handling.
    /// </summary>
    protected void SafeOnNavigatedFrom(IViewModel viewModel)
    {
        try { viewModel.OnNavigatedFrom(); }
        catch (Exception ex) { _exceptionHandlerService.HandleException(ex); }
    }
}
