using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.MasterData.Abstractions.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ISynergy.Framework.MasterData.Services;

/// <summary>Registers the dynamic master data collections of an application; see <c>AddMasterData</c>.</summary>
public sealed class MasterDataBuilder
{
    internal MasterDataBuilder(IServiceCollection services)
    {
        Services = services;
    }

    /// <summary>Gets the service collection the registrations are added to.</summary>
    public IServiceCollection Services { get; }

    /// <summary>
    /// Registers a dynamic collection, for example the VAT codes of an application. The collection is a singleton and its
    /// <typeparamref name="TProvider"/> is created by dependency injection as a singleton too: a provider that needs a scoped
    /// dependency (an Entity Framework context) takes an <see cref="IServiceScopeFactory"/> and creates a scope for each load.
    /// Registering the same item and key types twice keeps the first registration.
    /// </summary>
    /// <typeparam name="TItem">The type of the items.</typeparam>
    /// <typeparam name="TKey">The type of the key. A <see cref="string"/> key is compared without regard to case.</typeparam>
    /// <typeparam name="TProvider">The provider that loads the items.</typeparam>
    /// <param name="keySelector">Selects the key of an item.</param>
    /// <param name="expiry">How long a snapshot is fresh, or <c>null</c> when it never expires. An expired snapshot is still served; see <see cref="IMasterDataCollection.IsExpired"/>.</param>
    /// <param name="searchTexts">The texts of an item that <see cref="IMasterDataCollection{TItem, TKey}.Search"/> matches, or <c>null</c> when the collection is not searchable.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="keySelector"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="expiry"/> is zero or negative.</exception>
    public MasterDataBuilder AddCollection<TItem, TKey, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TProvider>(
        Func<TItem, TKey> keySelector,
        TimeSpan? expiry = null,
        Func<TItem, string[]>? searchTexts = null)
        where TItem : class
        where TKey : notnull
        where TProvider : class, IMasterDataProvider<TItem>
    {
        ArgumentNullException.ThrowIfNull(keySelector);

        if (expiry is not null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(expiry.Value, TimeSpan.Zero, nameof(expiry));
        }

        if (Services.Any(descriptor => descriptor.ServiceType == typeof(IMasterDataCollection<TItem, TKey>)))
        {
            return this;
        }

        Services.TryAddSingleton<TProvider>();
        Services.AddSingleton<IMasterDataCollection<TItem, TKey>>(provider => new MasterDataCollection<TItem, TKey>(
            provider.GetRequiredService<TProvider>(),
            keySelector,
            expiry,
            searchTexts,
            provider.GetService<TimeProvider>() ?? TimeProvider.System));
        Services.AddSingleton<IMasterDataCollection>(provider => provider.GetRequiredService<IMasterDataCollection<TItem, TKey>>());

        return this;
    }
}
