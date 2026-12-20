using ISynergy.Framework.MasterData.Abstractions.Services;
using ISynergy.Framework.MasterData.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ISynergy.Framework.MasterData.Extensions;

/// <summary>Registers the master data service with dependency injection.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IMasterDataService"/>, <see cref="ICountryLookupService"/>, <see cref="ICurrencyLookupService"/>,
    /// <see cref="IContinentLookupService"/> and <see cref="ICultureLookupService"/> as singletons over the one static data set.
    /// A registration that already exists is kept, so an application can register its own service first.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <c>null</c>.</exception>
    public static IServiceCollection AddMasterData(this IServiceCollection services) =>
        services.AddMasterData(_ => { });

    /// <summary>
    /// Registers the master data service as <see cref="AddMasterData(IServiceCollection)"/> does, and lets the application
    /// register its dynamic collections, such as VAT codes. The service loads and clears every collection registered here.
    /// May be called more than once; the collections of all calls belong to the one service.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Registers the dynamic collections.</param>
    /// <returns>The same service collection.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="configure"/> is <c>null</c>.</exception>
    public static IServiceCollection AddMasterData(this IServiceCollection services, Action<MasterDataBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.TryAddSingleton<IMasterDataService>(provider => new MasterDataService(provider.GetServices<IMasterDataCollection>()));
        services.TryAddSingleton(MasterDataService.Default.Countries);
        services.TryAddSingleton(MasterDataService.Default.Currencies);
        services.TryAddSingleton(MasterDataService.Default.Continents);
        services.TryAddSingleton(MasterDataService.Default.Cultures);

        configure(new MasterDataBuilder(services));

        return services;
    }
}
