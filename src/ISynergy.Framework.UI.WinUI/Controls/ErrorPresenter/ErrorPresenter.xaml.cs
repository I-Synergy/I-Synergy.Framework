using ISynergy.Framework.Core.Abstractions.Base;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.ComponentModel;
using Microsoft.UI.Xaml.Markup;

namespace ISynergy.Framework.UI.Controls;

/// <summary>
/// Class ErrorPresenter. This class cannot be inherited.
/// Implements the <see cref="UserControl" />
/// Implements the <see cref="IComponentConnector" />
/// </summary>
/// <seealso cref="UserControl" />
/// <seealso cref="IComponentConnector" />
public sealed partial class ErrorPresenter : UserControl
{
    private IObservableValidatedClass? _observed;

    /// <summary>
    /// Gets the data context as an object with validation errors.
    /// </summary>
    private IObservableValidatedClass? Validated => DataContext as IObservableValidatedClass;

    /// <summary>
    /// Gets the messages of the validation errors shown in the list.
    /// </summary>
    private ErrorMessageList Messages { get; } = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ErrorPresenter"/> class.
    /// </summary>
    public ErrorPresenter()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => OnViewModelChanged();
        Loaded += (_, _) => OnViewModelChanged();
        Unloaded += OnPresenterUnloaded;
    }

    private void OnViewModelChanged()
    {
        Observe(Validated);
        Bindings.Update();
    }

    private void OnPresenterUnloaded(object sender, RoutedEventArgs e) => Observe(null);

    private void Observe(IObservableValidatedClass? viewModel)
    {
        if (_observed is not null)
            _observed.PropertyChanged -= OnViewModelPropertyChanged;

        _observed = viewModel;

        if (_observed is not null)
            _observed.PropertyChanged += OnViewModelPropertyChanged;

        Messages.Attach(_observed?.Errors);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IObservableValidatedClass.Errors))
            Messages.Attach(_observed?.Errors);
    }
}
