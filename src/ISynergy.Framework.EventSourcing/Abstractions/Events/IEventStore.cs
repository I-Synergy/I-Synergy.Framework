using ISynergy.Framework.EventSourcing.Models;

namespace ISynergy.Framework.EventSourcing.Abstractions.Events;

/// <summary>
/// Provides append-only storage and retrieval of domain events, with optional snapshot support.
/// </summary>
/// <remarks>
/// All read methods are implicitly scoped to the current tenant. Concrete implementations
/// must resolve the tenant from an injected provider (e.g. <c>ITenantProvider</c>) and apply
/// it as a filter on every query — analogous to how <c>ApplyTenantFilters()</c> works in the
/// EF Core DbContext base.
/// </remarks>
public interface IEventStore
{
    /// <summary>
    /// Appends a new event to the store and returns the resulting aggregate version.
    /// </summary>
    /// <param name="tenantId">
    /// The tenant that owns this event stream. Must be stored alongside the event and used
    /// to scope all subsequent reads for this aggregate.
    /// </param>
    /// <param name="aggregateType">The aggregate type name (e.g. "Order").</param>
    /// <param name="aggregateId">The aggregate instance identifier.</param>
    /// <param name="expectedVersion">
    /// The version the caller expects the aggregate stream to be at before this event is written.
    /// Use the value of <see cref="ISynergy.Framework.EventSourcing.Abstractions.Aggregates.IAggregateRoot{TId}.Version"/> captured before new events were raised.
    /// The store must reject the append when the persisted version does not match, preventing
    /// lost-update conflicts when multiple writers target the same aggregate concurrently.
    /// </param>
    /// <param name="event">The domain event to persist. The event type name is derived from the runtime type.</param>
    /// <param name="metadataJson">Optional metadata serialized as a JSON string (e.g. correlation ID, causation ID) to be stored alongside the event.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The aggregate version after this event was appended.</returns>
    Task<long> AppendEventAsync(
        Guid tenantId,
        string aggregateType,
        Guid aggregateId,
        long expectedVersion,
        IDomainEvent @event,
        string? metadataJson = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Appends several events to one aggregate stream and returns the resulting aggregate version.
    /// The events receive consecutive versions starting at <paramref name="expectedVersion"/> + 1.
    /// </summary>
    /// <remarks>
    /// Implementations should persist the whole batch atomically: either every event is stored or none is.
    /// The default implementation appends the events one at a time through <see cref="AppendEventAsync"/>, so a
    /// failure part way leaves the earlier events stored. Implementations that can write atomically, such as
    /// <c>EventStore</c>, override it.
    /// </remarks>
    /// <param name="tenantId">The tenant that owns this event stream.</param>
    /// <param name="aggregateType">The aggregate type name (e.g. "Order").</param>
    /// <param name="aggregateId">The aggregate instance identifier.</param>
    /// <param name="expectedVersion">The version the stream is at before the batch is written.</param>
    /// <param name="events">The events to persist, in order. An empty list returns <paramref name="expectedVersion"/>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The aggregate version after the last event was appended.</returns>
    async Task<long> AppendEventsAsync(
        Guid tenantId,
        string aggregateType,
        Guid aggregateId,
        long expectedVersion,
        IReadOnlyList<IDomainEvent> events,
        CancellationToken cancellationToken = default)
    {
        var version = expectedVersion;
        foreach (var @event in events)
            version = await AppendEventAsync(tenantId, aggregateType, aggregateId, version, @event, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

        return version;
    }

    /// <summary>
    /// Returns all events for a specific aggregate, optionally starting from a given version.
    /// Results are automatically scoped to the current tenant.
    /// </summary>
    Task<List<EventRecord>> GetEventsForAggregateAsync(
        string aggregateType,
        Guid aggregateId,
        long? fromVersion = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns events of a given type within an optional date range.
    /// Results are automatically scoped to the current tenant.
    /// </summary>
    Task<List<EventRecord>> GetEventsByTypeAsync(
        string eventType,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns events of the type <typeparamref name="TEvent"/> within an optional date range, matching every
    /// name under which that type can be stored (for example its full name and, where unambiguous, its short name).
    /// Results are automatically scoped to the current tenant.
    /// </summary>
    /// <typeparam name="TEvent">The domain event type to query.</typeparam>
    Task<List<EventRecord>> GetEventsByTypeAsync<TEvent>(
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        CancellationToken cancellationToken = default)
        where TEvent : IDomainEvent;

    /// <summary>
    /// Returns all events recorded on or after the specified timestamp.
    /// Results are automatically scoped to the current tenant.
    /// </summary>
    Task<List<EventRecord>> GetEventsSinceAsync(
        DateTimeOffset since,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the latest snapshot for an aggregate, or <c>null</c> if none exists.
    /// Results are automatically scoped to the current tenant.
    /// </summary>
    Task<Snapshot?> GetSnapshotAsync(
        Guid aggregateId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists a snapshot of an aggregate's state at a given version.
    /// The <see cref="Snapshot.TenantId"/> on the snapshot determines the tenant scope.
    /// </summary>
    Task SaveSnapshotAsync(
        Snapshot snapshot,
        CancellationToken cancellationToken = default);
}
