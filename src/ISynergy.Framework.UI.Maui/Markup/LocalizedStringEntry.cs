using ISynergy.Framework.Globalization.Services;
using System.Collections.Concurrent;
using System.ComponentModel;

namespace ISynergy.Framework.UI.Markup;

/// <summary>
/// A bindable view of one localized string, so XAML can use a compiled binding instead of a string path.
/// </summary>
/// <remarks>
/// There is exactly one entry per key. Each subscribes once to <see cref="LocalizedStrings.Default"/>, so the number of
/// subscriptions is bounded by the number of distinct keys and not by the number of bound elements.
/// </remarks>
internal sealed partial class LocalizedStringEntry : INotifyPropertyChanged
{
    private static readonly ConcurrentDictionary<string, Lazy<LocalizedStringEntry>> _entries = new(StringComparer.Ordinal);

    private readonly string _key;

    private LocalizedStringEntry(string key)
    {
        _key = key;
        LocalizedStrings.Default.PropertyChanged += OnLocalizedStringsChanged;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Gets the localized value of the key in the current language.
    /// </summary>
    public string Value => LocalizedStrings.Default[_key];

    /// <summary>
    /// Gets the entry for a key.
    /// </summary>
    /// <param name="key">The resource key.</param>
    /// <returns>The shared entry for <paramref name="key"/>.</returns>
    public static LocalizedStringEntry For(string key) =>
        _entries.GetOrAdd(key, static k => new Lazy<LocalizedStringEntry>(() => new LocalizedStringEntry(k))).Value;

    private void OnLocalizedStringsChanged(object? sender, PropertyChangedEventArgs e) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
}
