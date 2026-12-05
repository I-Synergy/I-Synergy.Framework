using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace ISynergy.Framework.UI;

/// <summary>
/// A WinRT-visible list that mirrors a ViewModel's item collection, so that a control's <c>ItemsSource</c> can bind to it.
/// </summary>
/// <remarks>
/// A Native AOT publish cannot create the WinRT bindable-vector interface for a managed collection that the WinRT compiler
/// did not see (for example <c>ObservableCollection&lt;TModel&gt;</c> of the ViewModel); the control then reads zero items.
/// This class is declared <c>partial</c> in this assembly, so the WinRT source generator emits the interfaces for it. It
/// copies the items and re-copies them whenever the source changes.
/// </remarks>
internal sealed partial class SelectionItemList : ObservableCollection<object?>
{
    private INotifyCollectionChanged? _source;

    /// <summary>
    /// Mirrors <paramref name="source"/> from now on and copies its current items.
    /// </summary>
    /// <param name="source">The ViewModel items, or <c>null</c> when there are none.</param>
    public void Attach(IEnumerable? source)
    {
        if (_source is not null)
            _source.CollectionChanged -= OnSourceCollectionChanged;

        _source = source as INotifyCollectionChanged;

        if (_source is not null)
            _source.CollectionChanged += OnSourceCollectionChanged;

        Copy(source);
    }

    private void OnSourceCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        Copy(sender as IEnumerable);

    private void Copy(IEnumerable? source)
    {
        Clear();

        if (source is null)
            return;

        foreach (var item in source)
            Add(item);
    }
}
