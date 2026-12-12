using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace ISynergy.Framework.UI.Controls;

/// <summary>
/// The messages of a collection of validation errors, kept up to date with it. The error list binds to the strings,
/// because an item template cannot name <see cref="KeyValuePair{TKey, TValue}"/> as its data type and a binding by
/// property name does not work under Native AOT.
/// </summary>
internal sealed partial class ErrorMessageList : ObservableCollection<string>
{
    private ObservableCollection<KeyValuePair<string, string>>? _source;

    /// <summary>
    /// Shows the messages of <paramref name="source"/> and follows its changes.
    /// </summary>
    /// <param name="source">The errors, or <c>null</c> to show none and follow nothing.</param>
    public void Attach(ObservableCollection<KeyValuePair<string, string>>? source)
    {
        if (_source is not null)
            _source.CollectionChanged -= OnSourceCollectionChanged;

        _source = source;

        if (_source is not null)
            _source.CollectionChanged += OnSourceCollectionChanged;

        Copy();
    }

    private void OnSourceCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Copy();

    private void Copy()
    {
        var messages = _source?.Select(error => error.Value).ToList() ?? [];

        if (this.SequenceEqual(messages))
            return;

        Clear();

        foreach (var message in messages)
            Add(message);
    }
}
