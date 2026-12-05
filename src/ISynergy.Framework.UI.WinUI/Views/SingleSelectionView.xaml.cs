using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.UI.Abstractions.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System.ComponentModel;

namespace ISynergy.Framework.UI;

/// <summary>
/// A selection view hardcoded to single-selection mode.
/// </summary>
public partial class SingleSelectionView : ISynergy.Framework.UI.Controls.View, ISingleSelectionView
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SingleSelectionView"/> class.
    /// </summary>
    public SingleSelectionView()
    {
        InitializeComponent();
        DataContextChanged += SingleSelectionView_DataContextChanged;
        DataSummary.SelectionChanged += DataSummary_SelectionChanged;
    }

    /// <summary>
    /// The items shown in the list. A WinRT-visible mirror of the ViewModel items; see <see cref="SelectionItemList"/>.
    /// </summary>
    internal SelectionItemList ItemsAdapter { get; } = new();

    /// <summary>
    /// The Select button's command. A WinRT-visible forwarder to the ViewModel's select command; see <see cref="SelectionCommand"/>.
    /// </summary>
    internal SelectionCommand SelectCommandAdapter { get; } = new();

    /// <summary>
    /// The Cancel button's command. A WinRT-visible forwarder to the ViewModel's cancel command; see <see cref="SelectionCommand"/>.
    /// </summary>
    internal SelectionCommand CancelCommandAdapter { get; } = new();

    private INotifyPropertyChanged? _observedViewModel;

    private void DataSummary_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is ISingleSelectionViewModel viewModel)
        {
            viewModel.SetSelectedItem(DataSummary.SelectedItem);
            viewModel.SelectCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>
    /// The selection ViewModel, typed so that the compiled <c>x:Bind</c> expressions in the XAML can reach its members.
    /// </summary>
    /// <remarks>
    /// String-path <c>{Binding}</c> resolves members by reflection at run time, which a Native AOT publish does not keep,
    /// so the bindings silently stay empty. <c>x:Bind</c> is compiled. Re-evaluated by <c>Bindings.Update()</c> whenever
    /// the DataContext changes.
    /// </remarks>
    private ISelectionViewModel? Selection => ViewModel as ISelectionViewModel;

    private void SingleSelectionView_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        Bindings.Update();
        ObserveViewModel();
        AttachAdapters();

        if (ViewModel is ISingleSelectionViewModel viewModel
            && viewModel.SelectedItem is not null)
        {
            DataSummary.SelectedItem = viewModel.SelectedItem;
        }
    }

    private void ObserveViewModel()
    {
        if (_observedViewModel is not null)
            _observedViewModel.PropertyChanged -= ViewModel_PropertyChanged;

        _observedViewModel = ViewModel as INotifyPropertyChanged;

        if (_observedViewModel is not null)
            _observedViewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    private void AttachAdapters()
    {
        var selection = Selection;
        ItemsAdapter.Attach(selection?.Items);
        SelectCommandAdapter.Attach(selection?.SelectCommand);
        CancelCommandAdapter.Attach(selection?.CancelCommand);
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ISelectionViewModel.Items))
            ItemsAdapter.Attach(Selection?.Items);
    }

    private void SearchQuery_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
        SelectionViewCommands.Refresh(ViewModel, sender.Text);

    private void DataSummary_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        SelectionViewCommands.Select(ViewModel);
}
