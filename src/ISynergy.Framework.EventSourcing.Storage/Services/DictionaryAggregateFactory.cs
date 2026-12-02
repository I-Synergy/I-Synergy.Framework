using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;

namespace ISynergy.Framework.EventSourcing.Storage.Services;

/// <summary>
/// <see cref="IAggregateFactory"/> backed by an explicit map from aggregate type name to a factory delegate.
/// Reflection-free, so it is safe for trimmed and Native AOT applications.
/// </summary>
/// <example>
/// <code>
/// new DictionaryAggregateFactory(new Dictionary&lt;string, Func&lt;AggregateRoot&lt;Guid&gt;&gt;&gt;
/// {
///     [nameof(Order)] = () =&gt; new Order(),
/// });
/// </code>
/// </example>
public sealed class DictionaryAggregateFactory : IAggregateFactory
{
    private readonly IReadOnlyDictionary<string, Func<AggregateRoot<Guid>>> _factories;

    /// <summary>
    /// Initializes a new instance of the <see cref="DictionaryAggregateFactory"/> class.
    /// </summary>
    /// <param name="factories">
    /// The factory delegates keyed by aggregate type name. Names are matched exactly (ordinal), like the short type
    /// name that <see cref="ReflectionAggregateFactory"/> matches.
    /// </param>
    public DictionaryAggregateFactory(IReadOnlyDictionary<string, Func<AggregateRoot<Guid>>> factories) =>
        _factories = factories ?? throw new ArgumentNullException(nameof(factories));

    /// <inheritdoc />
    public AggregateRoot<Guid>? Create(string aggregateTypeName) =>
        _factories.TryGetValue(aggregateTypeName, out var factory) ? factory() : null;
}
