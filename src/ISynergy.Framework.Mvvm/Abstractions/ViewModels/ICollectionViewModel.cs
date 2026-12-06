using System.Windows.Input;

namespace ISynergy.Framework.Mvvm.Abstractions.ViewModels;

/// <summary>
/// The commands of a view model that holds a collection, without the item type. A view that serves every item type
/// (a menu, for example) can bind to them with compiled bindings, which cannot name an open generic type.
/// </summary>
public interface ICollectionViewModel : IDialogViewModel
{
    /// <summary>
    /// Gets the command that adds an item.
    /// </summary>
    ICommand? AddCommand { get; }

    /// <summary>
    /// Gets the command that edits an item.
    /// </summary>
    ICommand? EditCommand { get; }

    /// <summary>
    /// Gets the command that deletes an item.
    /// </summary>
    ICommand? DeleteCommand { get; }

    /// <summary>
    /// Gets the command that reloads the collection.
    /// </summary>
    ICommand? RefreshCommand { get; }
}
