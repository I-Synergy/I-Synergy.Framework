using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Core.Enumerations;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.Commands;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using Microsoft.AspNetCore.Components;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Windows.Input;

namespace ISynergy.Framework.UI.Components.Controls;

[Bindable(true)]
[Lifetime(Lifetimes.Scoped)]
public partial class View<TViewModel> : ComponentBase, IView
    where TViewModel : class, IViewModel
{
    /// <summary>
    /// Gets or sets the viewmodel and data context for a view.
    /// </summary>
    /// <value>The data context.</value>
    [Inject] public required TViewModel ViewModel { get; set; }

    /// <summary>
    /// Gets or sets the IsEnabled property value.
    /// </summary>
    [Parameter] public bool IsEnabled { get; set; }

    /// <summary>
    /// Collection of commands that have been subscribed to for CanExecuteChanged events.
    /// </summary>
    private readonly List<ICommand> _subscribedCommands = new();

    IViewModel IView.ViewModel
    {
        get => ViewModel;
        set => ViewModel = (TViewModel)value;
    }

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        if (ViewModel is not null)
        {
            if (!ViewModel.IsInitialized)
                await ViewModel.InitializeAsync();

            ViewModel.PropertyChanged += OnViewModelPropertyChanged;

            SubscribeToViewModelCommands();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // View models can raise change notifications from background work; rendering must run on the renderer's dispatcher.
        _ = InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Automatically subscribes to CanExecuteChanged events for all ICommand properties in the ViewModel.
    /// </summary>
    /// <remarks>
    /// When <typeparamref name="TViewModel"/> implements <see cref="ICommandProvider"/>, commands are
    /// discovered via <see cref="ICommandProvider.GetCommands"/> — this path is AOT-safe.
    /// For ViewModels that do not implement <see cref="ICommandProvider"/>, a reflection-based fallback
    /// is used. The fallback uses reflection and is not trim-safe.
    /// Implement <see cref="ICommandProvider"/> on your ViewModels to use Blazor WASM AOT compilation.
    /// </remarks>
    private void SubscribeToViewModelCommands()
    {
        if (ViewModel is null)
            return;

        if (ViewModel is ICommandProvider provider)
        {
            foreach (var command in provider.GetCommands())
            {
                command.CanExecuteChanged += OnCommandCanExecuteChanged;
                _subscribedCommands.Add(command);
            }
        }
        else
        {
            SubscribeToViewModelCommandsViaReflection(ViewModel);
        }
    }

    /// <summary>
    /// Reflection-based fallback for command subscription.
    /// Trim-safe because IViewModel preserves the public properties of every implementation;
    /// implementing <see cref="ICommandProvider"/> still avoids the reflection.
    /// </summary>
    /// <param name="viewModel">The ViewModel instance to scan for command properties.</param>
    private void SubscribeToViewModelCommandsViaReflection(ISynergy.Framework.Mvvm.Abstractions.ViewModels.IViewModel viewModel)
    {
        var commandProperties = viewModel.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => typeof(ICommand).IsAssignableFrom(p.PropertyType))
            .ToList();

        foreach (var property in commandProperties)
        {
            if (property.GetValue(viewModel) is ICommand command)
            {
                command.CanExecuteChanged += OnCommandCanExecuteChanged;
                _subscribedCommands.Add(command);
            }
        }
    }

    /// <summary>
    /// Unsubscribes from CanExecuteChanged events for all subscribed commands.
    /// </summary>
    private void UnsubscribeFromViewModelCommands()
    {
        foreach (var command in _subscribedCommands)
        {
            command.CanExecuteChanged -= OnCommandCanExecuteChanged;
        }

        _subscribedCommands.Clear();
    }

    /// <summary>
    /// Handles CanExecuteChanged events from commands and triggers a UI refresh.
    /// </summary>
    private void OnCommandCanExecuteChanged(object? sender, EventArgs e)
    {
        // Commands can report CanExecute changes from background work; switch to the renderer's dispatcher first.
        _ = InvokeAsync(StateHasChanged);
    }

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
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing && ViewModel is not null)
        {
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            UnsubscribeFromViewModelCommands();
            ViewModel.Dispose();
        }

        // free native resources if there are any.
    }
    #endregion
}
