---
name: isynergy-framework-mvvm
description: "I-Synergy Framework: Use when a project builds view models, commands, collections, dialogs, selections or wizards with ISynergy.Framework.Mvvm, or depends on its service abstractions (dialog, navigation, theme, blade, file). Typical requests - create a ViewModel, RelayCommand, AsyncRelayCommand, cancel or time out a command, ViewModelCollection, ViewModelDialog, ViewModelSelectable, SubmitCommand, IDialogService, INavigationService, IThemeService, ICommandProvider. Key type names - ViewModel, ICommonServices, AsyncRelayCommand, AsyncRelayCommandOptions, CommandExceptionDispatcher."
---

# Mvvm

## Packages

- `ISynergy.Framework.Mvvm`: view model base classes, commands, view model and service abstractions. It registers nothing and implements no dialog or navigation service; the platform heads (`ISynergy.Framework.UI.Maui`, `.UI.WinUI`, `.UI.WPF`, `.UI.Blazor`) do.

Targets net10.0, and net11.0 when the SDK is 11 or later. It depends on `ISynergy.Framework.Core` (`ObservableClass`, the messenger, validation).

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). This skill describes the source with the CHANGELOG `Unreleased` entries applied. Check the installed package's CHANGELOG before relying on an older behavior.

Breaking changes that affect Mvvm consumers in `Unreleased`:

- `ObservableValidatedClass` is removed. Replace it with `ObservableClass` in base lists, `is`/`as` checks and constraints. `ObservableClass` now carries validation.
- `MessageBoxImages` loses the aliases `Hand`, `Stop`, `Exclamation` and `Asterisk`. Use `Error`, `Warning`, `Information` or `Question`.
- `IThemeService` gains `Theme`, `AccentColor`, `ThemeChanged`, `SetTheme(Themes)` and `SetAccentColor(string)`. `Themes.Default` means the operating system's theme.
- `ICollectionViewModel` is new: the add, edit, delete and refresh commands of a collection without its item type.

## Registration

The framework does not discover view models at runtime in trimmed or AOT builds. Register them explicitly in the head's `RegisterTypes` callback, or with the `ISynergy.Framework.UI` extension methods:

- `RegisterViewModel(Type)` registers the view model as scoped, under its interface and its concrete type (`TryAdd`). An overload takes a `ServiceLifetime`.
- `RegisterView(Type)` and `RegisterWindow(Type)` register views and windows under their interfaces.

The head registers the framework's own view models itself (`RegisterFrameworkViewModels`).

## View models

`ViewModel` is abstract. Its constructor takes `ICommonServices` and `ILogger<ViewModel>`. A subclass passes its own `ILogger<T>`, which converts by covariance.

<!-- example: mvvm.viewmodel -->
```csharp
public sealed class CounterViewModel : ViewModel
{
    private readonly IDialogService _dialogService;

    public CounterViewModel(
        ICommonServices commonServices,
        IDialogService dialogService,
        ILogger<CounterViewModel> logger)
        : base(commonServices, logger)
    {
        _dialogService = dialogService;

        IncrementCommand = new RelayCommand(() => Counter++);
        DecrementCommand = new RelayCommand(() => Counter--, () => Counter > 0);
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => Counter > 0);
    }

    public int Counter
    {
        get => GetValue<int>();
        set => SetValue(value);
    }

    public RelayCommand IncrementCommand { get; }
    public RelayCommand DecrementCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _dialogService.ShowInformationAsync($"Counter is {Counter}", "Saved");
    }
}
```

- Properties use `GetValue<T>()` and `SetValue(value)` from `ObservableClass`, which raise `PropertyChanged`.
- Members: `Title`, `IsInitialized`, `IsRefreshing`, `Parameter`, `CanClose`, `IsCancelled`, `CloseCommand`, `CancelCommand`, the `Cancelled` and `Closed` events. Virtual methods: `InitializeAsync()`, `Cleanup(bool isClosing = true)`, `ReleaseBackgroundResources()`, `OnNavigatedTo()`, `OnNavigatedFrom()`, `CancelAsync()`, `CloseAsync()`.
- `Dispose()` unregisters the view model from the messenger, clears its events and disposes its close and cancel commands.
- On `UserSignedInMessage` the view model sets `IsInitialized` to false, runs `Cleanup()` and then `InitializeAsync()`. That runs fire-and-forget, so an exception from `InitializeAsync()` is logged by the view model, not thrown to the sender.

Specialized bases, for the common screen shapes (not exhaustive):

- `ViewModelSelectable<TModel>`: `SelectedItem`, `SetSelectedItem(item, isUpdate)`, `SubmitCommand`, `SubmitAsync`, and a `Submitted` event. Submitting validates, raises `Submitted` and closes.
- `ViewModelDialog<TModel>`, `ViewModelBlade<TModel>`, `ViewModelNavigation<TModel>`, `ViewModelSummary<TModel>`, `WizardViewModelBase<TModel>`, and the single and multiple selection dialog and blade bases.
- `ViewModelCollection<TModel>`: `Items`, and `AddCommand`, `EditCommand`, `DeleteCommand`, `RefreshCommand`, `SearchCommand`. Subclasses implement `AddAsync`, `EditAsync`, `RemoveAsync` and `SearchAsync`, and override `RetrieveItemsAsync` to load data. `InitializeAsync` refreshes once unless `DisableRefreshOnInitialization` is set.

## Commands

- `RelayCommand`, `RelayCommand<T>`: synchronous. `AsyncRelayCommand`, `AsyncRelayCommand<T>`: asynchronous. Every class has overloads with `canExecute`, with `AsyncRelayCommandOptions`, and with a `TimeSpan` timeout. The cancelable overloads take a `CancellationToken`.
- `AsyncRelayCommandOptions` is a flags enum: `None`, `AllowConcurrentExecutions`, `FlowExceptionsToTaskScheduler`. The constructors without options use `FlowExceptionsToTaskScheduler`.
- While a command runs, `CanExecute` is false and a second `Execute` or `ExecuteAsync` returns without running, unless `AllowConcurrentExecutions` is set.
- `Cancel()` cancels the running cancelable execution. `IsRunning`, `IsCancellationRequested`, `ExecutionTask` and `CanBeCanceled` report its state.

<!-- example: mvvm.commands -->
```csharp
var refresh = new AsyncRelayCommand(RefreshAsync);
var load = new AsyncRelayCommand(LoadAsync, TimeSpan.FromSeconds(30));
var poll = new AsyncRelayCommand(PollAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions);
```

- A command without a token ignores its `TimeSpan`. The timeout applies only to the `CancellationToken` overloads, and their default is 5 minutes.
- Exceptions: with `FlowExceptionsToTaskScheduler`, a fault that is already present when `Execute` returns goes to `CommandExceptionDispatcher.UnhandledCommandException`. A later fault is an unobserved task exception, which the head's `Application` handles. With `None`, exceptions are only written to the debug output.

<!-- example: mvvm.exceptions -->
```csharp
CommandExceptionDispatcher.UnhandledCommandException += (sender, e) =>
    logger.LogError(e.Exception, "A command failed");
```

<!-- example: mvvm.cancel -->
```csharp
var command = new AsyncRelayCommand(LoadAsync, TimeSpan.FromMinutes(2));

command.Execute(null);
command.Cancel();
```

- `ICommandProvider.GetCommands()` lets `View<TViewModel>` subscribe to command state changes without reflection. Implement it on view models that are used in a trimmed or AOT build.

## Service abstractions

These are interfaces in `ISynergy.Framework.Mvvm.Abstractions.Services`. A head implements them.

- `IDialogService`: `ShowInformationAsync(message, title)`, `ShowWarningAsync`, `ShowErrorAsync(message or exception, title)`, `ShowMessageAsync(message, title, buttons, notification)` returning `MessageBoxResults` (pass `defaultResult: MessageBoxResults.No` on a question about deleting, so that Enter does not delete; on Windows only, and an answer without a button throws `ArgumentException`), and `ShowDialogAsync<TWindow, TViewModel, TEntity>` with submitted, cancelled and closed handlers.
- `INavigationService`: `NavigateAsync<TViewModel>(...)`, `NavigateAsync<TViewModel, TView>(...)`, `NavigateModalAsync<TViewModel>`, `GoBackAsync`, `CleanBackStackAsync`.
- `IThemeService`: `ApplyTheme()`, `SetTheme(Themes)`, `SetAccentColor(string)`, plus the members listed under Version.
- Also: `IBladeService`, `IFileService<T>`, `IDownloadFileService`, `IClipboardService`, `ICameraService`, `IUpdateService`, `IMigrationService`. Their signatures are not covered here; read the interface file.

Messages `ShowInformationMessage`, `ShowWarningMessage` and `ShowErrorMessage` are sent through the messenger. The head's `Application` shows them with `IDialogService`.

## Behavior that surprises

- `ViewModelCollection<TModel>.SubmitAsync` and `ViewModelNavigation<TModel>.SubmitAsync` hide (`new`) the base method. Calling them through the base type or an interface runs the base method, which closes the view model. Call them on the concrete type, or do not bind a collection's `SubmitCommand` expecting the view to stay open.
- The default `RetrieveItemsAsync` clears `Items` and adds nothing. Override it to load.
- `AsyncRelayCommand` does not time out a `Func<Task>` command, whatever `TimeSpan` you pass. Pass a `CancellationToken` overload when a timeout matters.
- The timeout of a cancelable command starts when that execution starts. Executions do not share a deadline.
- A command call during a run is dropped silently. Check `IsRunning` when the caller needs to know.
- `ObservableClass` validation runs only when `Validator` is set. `Validate()` returns `true` for a class without a validator.

## Scope

This skill covers the main entry points. It is not exhaustive: the blade, wizard, summary and selection bases carry more members than shown.
