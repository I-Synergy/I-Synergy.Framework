using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.MasterData.Abstractions.Services;

/// <summary>
/// An immutable, keyed list of dynamic master data that an application loads, such as VAT codes, units or titles.
/// Every load builds a new snapshot that replaces the previous one atomically, so reads need no lock and never see a half-built list.
/// </summary>
/// <typeparam name="TItem">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the key. A <see cref="string"/> key is compared without regard to case.</typeparam>
/// <remarks>
/// Reading before the first successful load throws <see cref="InvalidOperationException"/>: an empty list that means "not
/// loaded yet" must not look like "there are no items". Reads never block and never reload; call <see cref="IMasterDataCollection.LoadAsync"/> or
/// <see cref="IMasterDataCollection.EnsureLoadedAsync"/> where the application refreshes its data.
/// </remarks>
public interface IMasterDataCollection<TItem, TKey> : IMasterDataCollection
    where TItem : class
    where TKey : notnull
{
    /// <summary>Gets a value indicating whether <see cref="Search"/> is available, that is, whether the collection was registered with searchable text.</summary>
    bool IsSearchable { get; }

    /// <summary>Gets every item of the current snapshot.</summary>
    /// <exception cref="InvalidOperationException">The collection is not loaded.</exception>
    IReadOnlyList<TItem> All { get; }

    /// <summary>Finds an item by its key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="item">The item when found.</param>
    /// <returns><c>true</c> when an item with the key exists.</returns>
    /// <exception cref="InvalidOperationException">The collection is not loaded.</exception>
    bool TryGetByKey(TKey key, [NotNullWhen(true)] out TItem? item);

    /// <summary>Determines whether an item with the key exists.</summary>
    /// <param name="key">The key.</param>
    /// <returns><c>true</c> when it exists.</returns>
    /// <exception cref="InvalidOperationException">The collection is not loaded.</exception>
    bool IsValidKey(TKey key);

    /// <summary>
    /// Searches the items by text. Case, accents and surrounding white space are ignored; a blank text finds nothing.
    /// </summary>
    /// <param name="text">The text to search for.</param>
    /// <returns>The matches, best match first.</returns>
    /// <exception cref="InvalidOperationException">The collection is not loaded.</exception>
    /// <exception cref="NotSupportedException">The collection was registered without searchable text; see <see cref="IsSearchable"/>.</exception>
    IReadOnlyList<TItem> Search(string? text);
}
