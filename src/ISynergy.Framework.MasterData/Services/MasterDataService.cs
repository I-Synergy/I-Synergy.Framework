using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Data;

namespace ISynergy.Framework.MasterData.Services;

/// <summary>
/// The master data service: the fixed lists of this package (built once, on first use, immutable and safe to use from any
/// thread) and the dynamic collections that an application registered.
/// </summary>
public sealed class MasterDataService : IMasterDataService
{
    private static readonly CountryLookupService SharedCountries = new(CountryData.All);
    private static readonly CurrencyLookupService SharedCurrencies = new(CurrencyData.All);
    private static readonly ContinentLookupService SharedContinents = new(ContinentData.All);
    private static readonly CultureLookupService SharedCultures = new(CultureData.All);

    private readonly IMasterDataCollection[] _collections;

    /// <summary>Gets the process-wide master data service with the fixed lists only, for code that does not use dependency injection.</summary>
    public static IMasterDataService Default { get; } = new MasterDataService([]);

    /// <summary>Creates the service.</summary>
    /// <param name="collections">The dynamic collections the application registered.</param>
    /// <exception cref="ArgumentNullException"><paramref name="collections"/> is <c>null</c>.</exception>
    public MasterDataService(IEnumerable<IMasterDataCollection> collections)
    {
        ArgumentNullException.ThrowIfNull(collections);

        _collections = [.. collections];
    }

    /// <inheritdoc/>
    public ICountryLookupService Countries => SharedCountries;

    /// <inheritdoc/>
    public ICurrencyLookupService Currencies => SharedCurrencies;

    /// <inheritdoc/>
    public IContinentLookupService Continents => SharedContinents;

    /// <inheritdoc/>
    public ICultureLookupService Cultures => SharedCultures;

    /// <inheritdoc/>
    public IMasterDataCollection<TItem, TKey> GetCollection<TItem, TKey>()
        where TItem : class
        where TKey : notnull =>
        _collections.OfType<IMasterDataCollection<TItem, TKey>>().FirstOrDefault()
            ?? throw new InvalidOperationException($"No master data collection of {typeof(TItem).Name} with key {typeof(TKey).Name} is registered.");

    /// <inheritdoc/>
    public Task LoadAsync(CancellationToken cancellationToken = default) =>
        Task.WhenAll(_collections.Select(collection => collection.LoadAsync(cancellationToken)));

    /// <inheritdoc/>
    public Task EnsureLoadedAsync(CancellationToken cancellationToken = default) =>
        Task.WhenAll(_collections.Select(collection => collection.EnsureLoadedAsync(cancellationToken)));

    /// <inheritdoc/>
    public void Clear()
    {
        foreach (var collection in _collections)
        {
            collection.Clear();
        }
    }
}
