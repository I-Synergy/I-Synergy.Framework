namespace ISynergy.Framework.MasterData.Abstractions.Services;

/// <summary>
/// The loading side of a dynamic master data collection, without its item and key types, so a service can load, refresh and
/// clear every collection it owns. See <see cref="IMasterDataCollection{TItem, TKey}"/> for the typed reads.
/// </summary>
public interface IMasterDataCollection
{
    /// <summary>Gets a value indicating whether a load has succeeded and the collection has not been cleared since.</summary>
    bool IsLoaded { get; }

    /// <summary>Gets the moment of the last successful load, or <c>null</c> when the collection is not loaded.</summary>
    DateTimeOffset? LoadedAt { get; }

    /// <summary>Gets a value indicating whether the snapshot is older than the expiry the collection was registered with. Always <c>false</c> without an expiry or when not loaded.</summary>
    bool IsExpired { get; }

    /// <summary>
    /// Loads the items from the provider and replaces the snapshot. Concurrent calls share one load. When the load fails the
    /// previous snapshot is kept and the exception is rethrown; a collection that was never loaded stays not loaded.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the load.</param>
    /// <returns>A task that completes when the new snapshot is in place.</returns>
    /// <exception cref="InvalidOperationException">The provider returned no list, a null item, an item with a null key, or two items with the same key.</exception>
    Task LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Loads the collection when it is not loaded or has expired, and does nothing otherwise.</summary>
    /// <param name="cancellationToken">A token to cancel the load.</param>
    /// <returns>A task that completes when the collection is loaded and not expired.</returns>
    Task EnsureLoadedAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Discards the snapshot. Afterwards the collection is not loaded, so a read throws until the next load. A load that is
    /// already in progress is not cancelled and loads the collection again when it completes.
    /// </summary>
    void Clear();
}
