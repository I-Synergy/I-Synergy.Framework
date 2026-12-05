using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;

namespace ISynergy.Framework.EventSourcing.Storage.Services;

/// <summary>
/// <see cref="IAggregateFactory"/> backed by an explicit map from aggregate type name to a factory delegate.
/// It performs no reflection, so it is safe for trimmed and Native AOT applications.
/// </summary>
/// <remarks>
/// Build the map with <see cref="Register{TAggregate}(IDictionary{string, Func{AggregateRoot{Guid}}}, string?)"/>, or
/// write the entries directly. Keys are matched exactly (ordinal).
/// </remarks>
/// <example>
/// <code>
/// var factories = new Dictionary&lt;string, Func&lt;AggregateRoot&lt;Guid&gt;&gt;&gt;();
/// DictionaryAggregateFactory.Register&lt;Order&gt;(factories);
/// services.AddEventArchiving(configuration, factories);
/// </code>
/// </example>
public sealed class DictionaryAggregateFactory : IAggregateFactory
{
    private readonly IReadOnlyDictionary<string, Func<AggregateRoot<Guid>>> _factories;

    /// <summary>
    /// Initializes a new instance of the <see cref="DictionaryAggregateFactory"/> class.
    /// </summary>
    /// <param name="factories">
    /// The factory delegates keyed by aggregate type name, as stored with the events. Names are matched exactly (ordinal).
    /// </param>
    public DictionaryAggregateFactory(IReadOnlyDictionary<string, Func<AggregateRoot<Guid>>> factories) =>
        _factories = factories ?? throw new ArgumentNullException(nameof(factories));

    /// <summary>
    /// Registers <typeparamref name="TAggregate"/> in <paramref name="factories"/>, creating it with its parameterless
    /// constructor. This is reflection-free: the instance is created by <c>new TAggregate()</c>.
    /// </summary>
    /// <typeparam name="TAggregate">The aggregate type.</typeparam>
    /// <param name="factories">The map to add to.</param>
    /// <param name="name">
    /// The key to register under. Defaults to the full name. The short name is also registered, because
    /// <c>AggregateRepository&lt;TAggregate, TId&gt;</c> stores streams under the short name.
    /// </param>
    /// <exception cref="ArgumentException">
    /// A key is already registered, so the short name is ambiguous or the aggregate is registered twice.
    /// Pass <paramref name="name"/> to disambiguate.
    /// </exception>
    public static void Register<TAggregate>(
        IDictionary<string, Func<AggregateRoot<Guid>>> factories,
        string? name = null)
        where TAggregate : AggregateRoot<Guid>, new()
    {
        ArgumentNullException.ThrowIfNull(factories);

        Func<AggregateRoot<Guid>> factory = () => new TAggregate();
        var key = name ?? typeof(TAggregate).FullName!;
        var shortName = typeof(TAggregate).Name;
        var registerShortName = !string.Equals(shortName, key, StringComparison.Ordinal);

        // Check every key before writing any, so a rejected registration leaves the map unchanged.
        EnsureFree(factories, key, typeof(TAggregate));
        if (registerShortName)
            EnsureFree(factories, shortName, typeof(TAggregate));

        factories[key] = factory;
        if (registerShortName)
            factories[shortName] = factory;
    }

    /// <inheritdoc />
    public AggregateRoot<Guid>? Create(string aggregateTypeName) =>
        _factories.TryGetValue(aggregateTypeName, out var factory) ? factory() : null;

    private static void EnsureFree(IDictionary<string, Func<AggregateRoot<Guid>>> factories, string key, Type aggregateType)
    {
        if (factories.ContainsKey(key))
            throw new ArgumentException(
                $"The aggregate name '{key}' of '{aggregateType.FullName}' is already registered. " +
                "Register the aggregate under an explicit name.",
                nameof(factories));
    }
}
