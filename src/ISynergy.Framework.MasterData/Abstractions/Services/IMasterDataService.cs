namespace ISynergy.Framework.MasterData.Abstractions.Services;

/// <summary>
/// The master data service of this package: countries, currencies, continents and cultures. Everything refers to everything
/// else by ISO code (<c>NL</c>, <c>EUR</c>, <c>nl-NL</c>), never by a number that only means something inside one database.
/// </summary>
public interface IMasterDataService
{
    /// <summary>Gets the countries.</summary>
    ICountryLookupService Countries { get; }

    /// <summary>Gets the currencies.</summary>
    ICurrencyLookupService Currencies { get; }

    /// <summary>Gets the continents.</summary>
    IContinentLookupService Continents { get; }

    /// <summary>Gets the cultures.</summary>
    ICultureLookupService Cultures { get; }

    /// <summary>Gets a dynamic collection that the application registered, for example its VAT codes.</summary>
    /// <typeparam name="TItem">The type of the items.</typeparam>
    /// <typeparam name="TKey">The type of the key.</typeparam>
    /// <returns>The collection. It must be loaded before it is read; see <see cref="LoadAsync"/>.</returns>
    /// <exception cref="InvalidOperationException">No collection of these types is registered.</exception>
    IMasterDataCollection<TItem, TKey> GetCollection<TItem, TKey>()
        where TItem : class
        where TKey : notnull;

    /// <summary>
    /// Loads every registered dynamic collection. All of them are attempted; when one fails its exception is rethrown after
    /// the others have finished, and a collection that fails keeps its previous snapshot.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the loads.</param>
    /// <returns>A task that completes when every collection has loaded.</returns>
    Task LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Loads the registered collections that are not loaded or have expired. The fixed lists need no loading.</summary>
    /// <param name="cancellationToken">A token to cancel the loads.</param>
    /// <returns>A task that completes when every collection is loaded and not expired.</returns>
    Task EnsureLoadedAsync(CancellationToken cancellationToken = default);

    /// <summary>Discards the snapshot of every registered dynamic collection. The fixed lists are not affected.</summary>
    void Clear();
}
