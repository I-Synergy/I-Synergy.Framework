namespace ISynergy.Framework.MasterData.Abstractions.Services;

/// <summary>
/// Supplies the items of one dynamic master data collection, for example the VAT codes of an application, from the
/// store the application chooses (a database, a web service). The library never reads a store itself.
/// </summary>
/// <typeparam name="TItem">The type of the items.</typeparam>
/// <remarks>
/// The provider is resolved from dependency injection. The service that owns the collection is a singleton, so a provider
/// that needs a scoped dependency (an Entity Framework context) creates its own scope for each load.
/// </remarks>
public interface IMasterDataProvider<TItem>
    where TItem : class
{
    /// <summary>Loads every item of the collection.</summary>
    /// <param name="cancellationToken">A token to cancel the load.</param>
    /// <returns>The complete list of items. Two items must not have the same key.</returns>
    Task<IReadOnlyList<TItem>> LoadAsync(CancellationToken cancellationToken = default);
}
