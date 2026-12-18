using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using ISynergy.Framework.EventSourcing.Abstractions.Aggregates;
using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using ISynergy.Framework.EventSourcing.EntityFramework.Options;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Extensions;

/// <summary>
/// Extension methods for registering Event Sourcing EF Core services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="EventSourcingDbContext"/>, <see cref="EventStore"/>, an event type resolver built by
    /// scanning <paramref name="eventAssemblies"/>, and a <see cref="JsonSourceGeneratedEventSerializer"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="optionsAction">Configures the EF Core provider (e.g. <c>UseSqlServer</c>, <c>UseNpgsql</c>).</param>
    /// <param name="jsonTypeInfoResolver">
    /// Source-generated JSON metadata that declares every event type (a <see cref="System.Text.Json.Serialization.JsonSerializerContext"/> is one).
    /// </param>
    /// <param name="eventAssemblies">
    /// The assemblies that contain the event types. Scanning is eager: it runs now, and it fails now when an assembly
    /// cannot be read. Event types in assemblies not listed here are not found.
    /// </param>
    /// <returns>The <paramref name="services"/> for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Every concrete type that implements <see cref="IDomainEvent"/> in <paramref name="eventAssemblies"/> is
    /// registered. Events are stored under the full type name. Reads accept the full name and, where unambiguous, the
    /// short name. A name that two scanned types would share throws here.
    /// </para>
    /// <para>
    /// The scan is reflection-based and therefore annotated. Pass an explicit event type map to the overload that takes
    /// <see cref="IReadOnlyDictionary{TKey, TValue}"/> when publishing trimmed or with Native AOT.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// No assembly is given, or two event types resolve to the same name.
    /// </exception>
    [RequiresUnreferencedCode("Scans the named assemblies for event types by reflection. Pass an explicit event type map to the overload that takes IReadOnlyDictionary<string, Type> when trimming.")]
    [RequiresDynamicCode("Registers EventSourcingDbContext; EF Core is not Native AOT compatible.")]
    public static IServiceCollection AddEventSourcingEntityFramework(
        this IServiceCollection services,
        Action<DbContextOptionsBuilder> optionsAction,
        IJsonTypeInfoResolver jsonTypeInfoResolver,
        params Assembly[] eventAssemblies)
    {
        ArgumentNullException.ThrowIfNull(eventAssemblies);
        if (eventAssemblies.Length == 0)
            throw new ArgumentException("At least one assembly containing event types must be given.", nameof(eventAssemblies));

        var (readNames, writeNames) = ScanEventTypes(eventAssemblies);

        return RegisterCore(services, optionsAction, jsonTypeInfoResolver, new DictionaryEventTypeResolver(readNames, writeNames));
    }

    /// <summary>
    /// Registers the <see cref="EventSourcingDbContext"/>, <see cref="EventStore"/>,
    /// <see cref="DictionaryEventTypeResolver"/>, and <see cref="JsonSourceGeneratedEventSerializer"/>
    /// with the dependency injection container. This overload is explicit: it performs no assembly scan.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="optionsAction">
    /// Configures the EF Core provider (e.g. <c>UseSqlServer</c>, <c>UseNpgsql</c>).
    /// </param>
    /// <param name="jsonTypeInfoResolver">
    /// Source-generated JSON metadata with all event types declared via <c>[JsonSerializable(typeof(YourEventType))]</c>.
    /// A <see cref="System.Text.Json.Serialization.JsonSerializerContext"/> is one.
    /// </param>
    /// <param name="eventTypeMap">
    /// An explicit mapping from stored event type names to CLR types. Each key is a read name and the name written for its
    /// type. A type can be registered under one key only.
    /// </param>
    /// <returns>The <paramref name="services"/> for chaining.</returns>
    /// <example>
    /// <code>
    /// [JsonSerializable(typeof(OrderPlaced))]
    /// [JsonSerializable(typeof(OrderShipped))]
    /// public partial class OrderEventJsonContext : JsonSerializerContext { }
    ///
    /// services.AddEventSourcingEntityFramework(
    ///     o => o.UseNpgsql(connectionString),
    ///     jsonTypeInfoResolver: OrderEventJsonContext.Default,
    ///     eventTypeMap: new Dictionary&lt;string, Type&gt;
    ///     {
    ///         [nameof(OrderPlaced)]  = typeof(OrderPlaced),
    ///         [nameof(OrderShipped)] = typeof(OrderShipped),
    ///     });
    /// </code>
    /// </example>
    /// <remarks>
    /// Event serialization and type resolution are trim- and AOT-safe with this overload. EF Core's model building is
    /// not: the overload carries EF Core's contract (<c>RequiresUnreferencedCode</c> and <c>RequiresDynamicCode</c>)
    /// so that the warning appears at the registration call. See <see href="https://aka.ms/efcore-docs-trimming"/>.
    /// </remarks>
    [RequiresUnreferencedCode("Registers EventSourcingDbContext; EF Core is not trim compatible.")]
    [RequiresDynamicCode("Registers EventSourcingDbContext; EF Core is not Native AOT compatible.")]
    public static IServiceCollection AddEventSourcingEntityFramework(
        this IServiceCollection services,
        Action<DbContextOptionsBuilder> optionsAction,
        IJsonTypeInfoResolver jsonTypeInfoResolver,
        IReadOnlyDictionary<string, Type> eventTypeMap)
    {
        ArgumentNullException.ThrowIfNull(eventTypeMap);

        return RegisterCore(services, optionsAction, jsonTypeInfoResolver, new DictionaryEventTypeResolver(eventTypeMap));
    }

    /// <summary>
    /// Registers <see cref="AggregateRepository{TAggregate, TId}"/> as the
    /// <see cref="IAggregateRepository{TAggregate, TId}"/> implementation for the given aggregate.
    /// </summary>
    /// <typeparam name="TAggregate">The aggregate root type.</typeparam>
    /// <typeparam name="TId">
    /// The aggregate identifier type. Must be a <see cref="Guid"/> value type at runtime.
    /// </typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The <paramref name="services"/> for chaining.</returns>
    /// <example>
    /// <code>
    /// services
    ///     .AddEventSourcingEntityFramework(o => o.UseSqlServer(connectionString))
    ///     .AddAggregateRepository&lt;OrderAggregate, Guid&gt;();
    /// </code>
    /// </example>
    public static IServiceCollection AddAggregateRepository<TAggregate, TId>(
        this IServiceCollection services)
        where TAggregate : AggregateRoot<TId>, new()
        where TId : struct
    {
        services.AddScoped<IAggregateRepository<TAggregate, TId>, AggregateRepository<TAggregate, TId>>();
        return services;
    }

    /// <summary>
    /// Configures the tenant guard that checks caller-supplied tenant identifiers. Without this call the guard runs in
    /// <see cref="ISynergy.Framework.EventSourcing.Enumerations.TenantGuardModes.Ambient"/> mode.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the options, for example <c>o =&gt; o.Mode = TenantGuardModes.Strict</c>.</param>
    /// <returns>The <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection ConfigureEventSourcingTenantGuard(
        this IServiceCollection services,
        Action<EventSourcingTenantGuardOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<EventSourcingTenantGuardOptions>().Configure(configure);
        services.TryAddScoped<EventSourcingTenantGuard>();
        return services;
    }

    [RequiresUnreferencedCode("Registers EventSourcingDbContext; EF Core is not trim compatible.")]
    [RequiresDynamicCode("Registers EventSourcingDbContext; EF Core is not Native AOT compatible.")]
    private static IServiceCollection RegisterCore(
        IServiceCollection services,
        Action<DbContextOptionsBuilder> optionsAction,
        IJsonTypeInfoResolver jsonTypeInfoResolver,
        IEventTypeResolver eventTypeResolver)
    {
        services.AddDbContext<EventSourcingDbContext>(optionsAction);
        services.AddOptions<EventSourcingTenantGuardOptions>();
        services.TryAddScoped<EventSourcingTenantGuard>();
        services.AddScoped<IEventStore, EventStore>();
        services.AddSingleton(eventTypeResolver);
        services.AddSingleton<IEventSerializer>(new JsonSourceGeneratedEventSerializer(jsonTypeInfoResolver));
        return services;
    }

    /// <summary>
    /// Builds the read and write maps for every concrete event type in <paramref name="assemblies"/>. The scan is eager
    /// and deterministic: types are ordered by full name, and a name shared by two types is rejected.
    /// </summary>
    [RequiresUnreferencedCode("Enumerates the types of the given assemblies by reflection.")]
    private static (Dictionary<string, Type> ReadNames, Dictionary<Type, string> WriteNames) ScanEventTypes(Assembly[] assemblies)
    {
        var types = CollectEventTypes(assemblies);

        var readNames = new Dictionary<string, Type>(StringComparer.Ordinal);
        var writeNames = new Dictionary<Type, string>();

        foreach (var type in types)
        {
            // Add throws when two different types share a full name, so the collision is never silent.
            readNames.Add(type.FullName!, type);
            writeNames.Add(type, type.FullName!);
        }

        AddShortNames(types, readNames);

        return (readNames, writeNames);
    }

    /// <summary>
    /// Returns the concrete, non-generic event types of <paramref name="assemblies"/>, distinct and ordered by full name.
    /// </summary>
    [RequiresUnreferencedCode("Enumerates the types of the given assemblies by reflection.")]
    private static List<Type> CollectEventTypes(Assembly[] assemblies) =>
        assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericType: false } && typeof(IDomainEvent).IsAssignableFrom(type))
            .Distinct()
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Adds the short name of each type that has one, unless the short name is shared by two types.
    /// </summary>
    private static void AddShortNames(List<Type> types, Dictionary<string, Type> readNames)
    {
        foreach (var group in types.GroupBy(type => type.Name, StringComparer.Ordinal))
        {
            // An ambiguous short name is omitted: it would not identify one type.
            if (group.Count() > 1)
                continue;

            // A key that is already present can only be the full name of this same type: a short name without a dot
            // or plus sign is the full name of a top-level type in the global namespace, whose short name is the same
            // string, so that type is in this group and the group has more than one member and was skipped above.
            var type = group.Single();
            if (readNames.ContainsKey(group.Key))
                continue;

            readNames.Add(group.Key, type);
        }
    }
}
