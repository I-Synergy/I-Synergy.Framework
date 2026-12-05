using ISynergy.Framework.EventSourcing.Aggregates;

namespace ISynergy.Framework.EventSourcing.Storage.Abstractions;

/// <summary>
/// Creates a fresh aggregate instance from the aggregate type name stored with an event stream, so the event
/// archiver can build snapshots.
/// </summary>
/// <remarks>
/// <see cref="Services.DictionaryAggregateFactory"/> is the implementation. It is given the aggregate types explicitly
/// through <see cref="Services.DictionaryAggregateFactory.Register{TAggregate}"/>, so it is trim- and AOT-safe.
/// </remarks>
public interface IAggregateFactory
{
    /// <summary>
    /// Creates a new, empty aggregate for the given type name.
    /// </summary>
    /// <param name="aggregateTypeName">The aggregate type name as stored with the events.</param>
    /// <returns>A new aggregate, or <c>null</c> when no aggregate is known for <paramref name="aggregateTypeName"/>.</returns>
    AggregateRoot<Guid>? Create(string aggregateTypeName);
}
