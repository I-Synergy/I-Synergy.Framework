using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;
using ISynergy.Framework.EventSourcing.Storage.Configuration;
using ISynergy.Framework.EventSourcing.Storage.Services;
using Microsoft.Extensions.Configuration;
using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.EntityFramework;
using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EventSourcing.Storage.Extensions;

/// <summary>
/// Extension methods for registering event archive services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IEventArchiver"/> and <see cref="IEventArchiveReader"/> with the
    /// dependency injection container. Aggregate types are discovered by scanning the loaded assemblies.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An <see cref="IEventArchiveStorage"/> implementation must be registered separately
    /// (e.g. via <c>AddAzureEventArchiveStorage()</c> from
    /// <c>ISynergy.Framework.EventSourcing.Storage.Azure</c>).
    /// </para>
    /// <para>
    /// Not trim-compatible because of the assembly scan. When trimming, use the overload that takes the
    /// aggregate factories explicitly.
    /// </para>
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Used to bind <see cref="EventArchiveSettings"/>.</param>
    /// <returns>The <paramref name="services"/> for chaining.</returns>
    [RequiresUnreferencedCode("Registers ReflectionAggregateFactory, which discovers aggregate types by scanning the loaded assemblies; use the overload that accepts aggregate factories when trimming.")]
    public static IServiceCollection AddEventArchiving(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.ConfigureFromSection<EventArchiveSettings>(configuration.GetSection(EventArchiveSettings.SectionName), BindOptions, watchChanges: true);

        services.AddSingleton<IAggregateFactory, ReflectionAggregateFactory>();
        services.AddScoped<IEventArchiver, EventArchiver>();
        services.AddScoped<IEventArchiveReader, EventArchiveReader>();

        return services;
    }

    /// <summary>
    /// Registers <see cref="IEventArchiver"/> and <see cref="IEventArchiveReader"/> with the
    /// dependency injection container, creating aggregates from an explicit map instead of scanning assemblies.
    /// Trim- and AOT-safe with respect to aggregate discovery.
    /// </summary>
    /// <remarks>
    /// An <see cref="IEventArchiveStorage"/> implementation must be registered separately.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Used to bind <see cref="EventArchiveSettings"/>.</param>
    /// <param name="aggregateFactories">
    /// The factory delegates keyed by aggregate type name, as stored with the events
    /// (see <see cref="DictionaryAggregateFactory"/>).
    /// </param>
    /// <returns>The <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddEventArchiving(
        this IServiceCollection services,
        IConfiguration configuration,
        IReadOnlyDictionary<string, Func<AggregateRoot<Guid>>> aggregateFactories)
    {
        ArgumentNullException.ThrowIfNull(aggregateFactories);

        services.ConfigureFromSection<EventArchiveSettings>(configuration.GetSection(EventArchiveSettings.SectionName), BindOptions, watchChanges: true);

        services.AddSingleton<IAggregateFactory>(new DictionaryAggregateFactory(aggregateFactories));

        // Explicit factory delegate: no constructor discovery by reflection.
        services.AddScoped<IEventArchiver>(sp => new EventArchiver(
            sp.GetRequiredService<EventSourcingDbContext>(),
            sp.GetRequiredService<IEventArchiveStorage>(),
            sp.GetRequiredService<IEventTypeResolver>(),
            sp.GetRequiredService<IEventSerializer>(),
            sp.GetRequiredService<IOptions<EventArchiveSettings>>(),
            sp.GetRequiredService<IAggregateFactory>(),
            sp.GetRequiredService<ILogger<EventArchiver>>()));
        services.AddScoped<IEventArchiveReader, EventArchiveReader>();

        return services;
    }

    private static void BindOptions(EventArchiveSettings o, IConfiguration s)
    {
        o.RetentionDays = s.GetParsable(nameof(EventArchiveSettings.RetentionDays), o.RetentionDays);
        o.BatchSize = s.GetParsable(nameof(EventArchiveSettings.BatchSize), o.BatchSize);
    }
}
