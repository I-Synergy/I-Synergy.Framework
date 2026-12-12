using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.Models;
using Microsoft.EntityFrameworkCore;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

/// <summary>
/// EF Core implementation of <see cref="IEventStore"/>.
/// Appends events to the <c>EventStore</c> table and reads them back with automatic
/// tenant scoping via <see cref="EventSourcingDbContext"/>'s global query filter.
/// </summary>
/// <remarks>
/// Register as scoped (matches <see cref="EventSourcingDbContext"/> lifetime):
/// <code>
/// services.AddScoped&lt;IEventStore, EventStore&gt;();
/// </code>
/// </remarks>
public sealed class EventStore : IEventStore
{
    private readonly EventSourcingDbContext _context;
    private readonly ITenantService _tenantService;
    private readonly IEventTypeResolver _typeResolver;
    private readonly IEventSerializer _serializer;

    /// <summary>
    /// Initializes a new instance of <see cref="EventStore"/>.
    /// </summary>
    public EventStore(
        EventSourcingDbContext context,
        ITenantService tenantService,
        IEventTypeResolver typeResolver,
        IEventSerializer serializer)
    {
        _context = context;
        _tenantService = tenantService;
        _typeResolver = typeResolver;
        _serializer = serializer;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Performs an optimistic concurrency check before inserting: if the current highest version
    /// for <paramref name="aggregateId"/> does not match <paramref name="expectedVersion"/>, an
    /// <see cref="InvalidOperationException"/> is thrown. The unique DB index on
    /// <c>(AggregateId, AggregateVersion)</c> is the second line of defence: a race that passes the
    /// check and loses at the index surfaces as the <see cref="Microsoft.EntityFrameworkCore.DbUpdateException"/>
    /// raised by <c>SaveChangesAsync</c>, not as <see cref="InvalidOperationException"/>.
    /// </remarks>
    public async Task<long> AppendEventAsync(
        Guid tenantId,
        string aggregateType,
        Guid aggregateId,
        long expectedVersion,
        IDomainEvent @event,
        string? metadataJson = null,
        CancellationToken cancellationToken = default) =>
        await AppendCoreAsync(
            tenantId, aggregateType, aggregateId, expectedVersion, [@event], metadataJson, cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    /// <remarks>
    /// The whole batch is written by one <c>SaveChangesAsync</c> call, which EF Core runs in a single
    /// transaction, so either every event is stored or none is. The concurrency rules are those of
    /// <see cref="AppendEventAsync"/>.
    /// </remarks>
    public async Task<long> AppendEventsAsync(
        Guid tenantId,
        string aggregateType,
        Guid aggregateId,
        long expectedVersion,
        IReadOnlyList<IDomainEvent> events,
        CancellationToken cancellationToken = default) =>
        await AppendCoreAsync(
            tenantId, aggregateType, aggregateId, expectedVersion, events, metadataJson: null, cancellationToken)
            .ConfigureAwait(false);

    private async Task<long> AppendCoreAsync(
        Guid tenantId,
        string aggregateType,
        Guid aggregateId,
        long expectedVersion,
        IReadOnlyList<IDomainEvent> events,
        string? metadataJson,
        CancellationToken cancellationToken)
    {
        if (events.Count == 0)
            return expectedVersion;

        // Bypass the global tenant query filter so the version check uses the explicit tenantId.
        var hotVersion = await _context.Events
            .IgnoreQueryFilters()
            .Where(e => e.AggregateId == aggregateId && e.TenantId == tenantId)
            .OrderByDescending(e => e.AggregateVersion)
            .Select(e => (long?)e.AggregateVersion)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        // If no hot events exist the aggregate may have been archived: the snapshot
        // records the highest version that was moved to cold storage, which is the
        // true current version for concurrency purposes.
        var currentVersion = hotVersion ?? await _context.Snapshots
            .IgnoreQueryFilters()
            .Where(s => s.AggregateId == aggregateId && s.TenantId == tenantId)
            .Select(s => (long?)s.Version)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false) ?? 0L;

        if (currentVersion != expectedVersion)
            throw new InvalidOperationException(
                $"Optimistic concurrency conflict for aggregate {aggregateId}: " +
                $"expected version {expectedVersion} but current version is {currentVersion}.");

        var userName = _tenantService.UserName is { Length: > 0 } u ? u : null;
        var timestamp = DateTimeOffset.UtcNow;
        var records = new List<EventRecord>(events.Count);
        var version = expectedVersion;

        foreach (var @event in events)
        {
            version++;
            records.Add(new EventRecord(
                EventId: @event.EventId,
                TenantId: tenantId,
                AggregateType: aggregateType,
                AggregateId: aggregateId,
                AggregateVersion: version,
                EventType: _typeResolver.GetTypeName(@event.GetType()),
                Data: _serializer.Serialize(@event),
                Metadata: metadataJson,
                Timestamp: timestamp,
                UserId: userName,
                RecordType: EventRecordTypes.DomainEvent));
        }

        _context.Events.AddRange(records);

        try
        {
            await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Detach the rejected records so a later save on this context does not resend part of the batch.
            foreach (var record in records)
                _context.Entry(record).State = EntityState.Detached;

            throw;
        }

        return version;
    }

    /// <inheritdoc />
    public async Task<List<EventRecord>> GetEventsForAggregateAsync(
        string aggregateType,
        Guid aggregateId,
        long? fromVersion = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Events
            .Where(e => e.AggregateType == aggregateType && e.AggregateId == aggregateId);

        if (fromVersion.HasValue)
            query = query.Where(e => e.AggregateVersion >= fromVersion.Value);

        return await query
            .OrderBy(e => e.AggregateVersion)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<List<EventRecord>> GetEventsByTypeAsync(
        string eventType,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Events.Where(e => e.EventType == eventType);

        if (from.HasValue)
            query = query.Where(e => e.Timestamp >= from.Value);

        if (to.HasValue)
            query = query.Where(e => e.Timestamp <= to.Value);

        return await query
            .OrderBy(e => e.Timestamp)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Matches every name that <see cref="IEventTypeResolver.GetTypeNames"/> reports for <typeparamref name="TEvent"/>,
    /// so rows written under the full name and under any read alias are returned.
    /// </remarks>
    public async Task<List<EventRecord>> GetEventsByTypeAsync<TEvent>(
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        CancellationToken cancellationToken = default)
        where TEvent : IDomainEvent
    {
        var names = _typeResolver.GetTypeNames(typeof(TEvent)).ToArray();

        var query = _context.Events.Where(e => names.Contains(e.EventType));

        if (from.HasValue)
            query = query.Where(e => e.Timestamp >= from.Value);

        if (to.HasValue)
            query = query.Where(e => e.Timestamp <= to.Value);

        return await query
            .OrderBy(e => e.Timestamp)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<List<EventRecord>> GetEventsSinceAsync(
        DateTimeOffset since,
        CancellationToken cancellationToken = default) =>
        await _context.Events
            .Where(e => e.Timestamp >= since)
            .OrderBy(e => e.Timestamp)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<Snapshot?> GetSnapshotAsync(
        Guid aggregateId,
        CancellationToken cancellationToken = default) =>
        await _context.Snapshots
            .FirstOrDefaultAsync(s => s.AggregateId == aggregateId, cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    /// <remarks>
    /// Performs an upsert keyed by <see cref="Snapshot.AggregateId"/> and <see cref="Snapshot.TenantId"/> of the
    /// snapshot itself, not the ambient tenant. A snapshot older than the stored one is rejected, because replacing
    /// it would move the aggregate back in time.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// The stored snapshot for the same aggregate and tenant is at a higher version than <paramref name="snapshot"/>.
    /// </exception>
    public async Task SaveSnapshotAsync(Snapshot snapshot, CancellationToken cancellationToken = default)
    {
        var existing = await _context.Snapshots
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                s => s.AggregateId == snapshot.AggregateId && s.TenantId == snapshot.TenantId, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null && existing.Version > snapshot.Version)
            throw new InvalidOperationException(
                $"Snapshot for aggregate {snapshot.AggregateId} is at version {snapshot.Version}, " +
                $"which is older than the stored snapshot at version {existing.Version}.");

        if (existing is not null)
            _context.Snapshots.Remove(existing);

        _context.Snapshots.Add(snapshot);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
