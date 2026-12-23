using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.EntityFramework;
using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using ISynergy.Framework.EventSourcing.EntityFramework.Entities;
using ISynergy.Framework.EventSourcing.Models;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;
using ISynergy.Framework.EventSourcing.Storage.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.EventSourcing.Storage.Services;

/// <summary>
/// Implements the tiered storage archive job.
/// <list type="number">
/// <item>Finds streams with events older than the retention window.</item>
/// <item>Takes a snapshot at the archival boundary (so the hot-path AggregateRepository
///      can still load the aggregate from snapshot + remaining hot events).</item>
/// <item>Uploads the to-be-archived events to cold storage via <see cref="IEventArchiveStorage"/>.</item>
/// <item>Records an <see cref="EventArchiveIndex"/> row.</item>
/// <item>Deletes the archived event rows from PostgreSQL.</item>
/// </list>
/// <para>
/// This is a trusted cross-tenant job: it runs over every tenant and does not check the tenant guard.
/// Run it only from a host that controls its own schedule, not from a request.
/// </para>
/// </summary>
public sealed class EventArchiver : IEventArchiver
{
    private const int MinConsecutiveUploadFailures = 100;

    private readonly EventSourcingDbContext _context;
    private readonly IEventArchiveStorage _storage;
    private readonly IEventTypeResolver _typeResolver;
    private readonly IEventSerializer _serializer;
    private readonly EventArchiveSettings _settings;
    private readonly IAggregateFactory _aggregateFactory;
    private readonly ILogger<EventArchiver> _logger;

    /// <summary>Initializes a new instance of <see cref="EventArchiver"/>.</summary>
    public EventArchiver(
        EventSourcingDbContext context,
        IEventArchiveStorage storage,
        IEventTypeResolver typeResolver,
        IEventSerializer serializer,
        IOptions<EventArchiveSettings> settings,
        IAggregateFactory aggregateFactory,
        ILogger<EventArchiver> logger)
    {
        _context = context;
        _storage = storage;
        _typeResolver = typeResolver;
        _serializer = serializer;
        _settings = settings.Value;
        _aggregateFactory = aggregateFactory;
        _logger = logger;
    }

    public async Task<EventArchiveResult> ArchiveOldEventsAsync(CancellationToken ct = default)
    {
        var cutoff = DateTimeOffset.UtcNow.AddDays(-_settings.RetentionDays);

        // Find distinct streams that have events before the cutoff.
        // IgnoreQueryFilters so we operate across ALL tenants.
        var candidates = _context.Events
            .IgnoreQueryFilters()
            .Where(e => e.Timestamp < cutoff)
            .GroupBy(e => new { e.TenantId, e.AggregateType, e.AggregateId })
            .Select(g => new { g.Key.TenantId, g.Key.AggregateType, g.Key.AggregateId })
            // A deterministic order is required to page through the candidates.
            .OrderBy(s => s.TenantId)
            .ThenBy(s => s.AggregateType)
            .ThenBy(s => s.AggregateId);

        var run = new ArchiveRun(_settings.BatchSize, Math.Max(_settings.BatchSize, MinConsecutiveUploadFailures));

        while (!run.IsFinished)
        {
            // Candidates that stay eligible (skipped, failed or only partly drained) are passed over, so
            // streams that cannot be archived never keep the others out of the batch.
            var streams = await candidates
                .Skip(run.Retained)
                .Take(_settings.BatchSize)
                .ToListAsync(ct)
                .ConfigureAwait(false);

            if (streams.Count == 0)
                break;

            foreach (var stream in streams.TakeWhile(_ => !run.IsFinished))
            {
                run.Record(await TryArchiveStreamAsync(
                    stream.TenantId, stream.AggregateType, stream.AggregateId, cutoff, ct)
                    .ConfigureAwait(false));
            }
        }

        // Cold storage that keeps failing would otherwise make one run try every stream.
        if (run.UploadsKeepFailing)
            _logger.LogError("Archive run stopped after {Count} consecutive failed uploads.", run.FailedUploads);
        else
            _logger.LogInformation(
                "Archive complete: {Streams} streams, {Events} events archived, {Errors} errors",
                run.StreamsArchived, run.EventsArchived, run.Errors);

        return new EventArchiveResult(run.StreamsArchived, run.EventsArchived, run.Errors);
    }

    /// <summary>Archives one stream and reports a failure in the outcome, so that the run can continue.</summary>
    private async Task<StreamOutcome> TryArchiveStreamAsync(
        Guid tenantId,
        string aggregateType,
        Guid aggregateId,
        DateTimeOffset cutoff,
        CancellationToken ct)
    {
        StreamOutcome outcome;

        try
        {
            outcome = await ArchiveStreamAsync(tenantId, aggregateType, aggregateId, cutoff, ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            outcome = new StreamOutcome(0, RemainsEligible: true, ex);
        }

        if (outcome.Error is not null)
        {
            _logger.LogError(outcome.Error,
                "Failed to archive stream {AggregateType}/{AggregateId} for tenant {TenantId}",
                aggregateType, aggregateId, tenantId);
        }

        // Discard what this stream loaded or staged (a failed stream's snapshot and index row), so that the
        // next stream's SaveChanges cannot commit it and a long run does not keep every event tracked.
        _context.ChangeTracker.Clear();

        return outcome;
    }

    /// <returns>
    /// The number of events archived, and whether the stream still has events older than the cutoff in the hot tier.
    /// </returns>
    private async Task<StreamOutcome> ArchiveStreamAsync(
        Guid tenantId,
        string aggregateType,
        Guid aggregateId,
        DateTimeOffset cutoff,
        CancellationToken ct)
    {
        // Load the hot events in version order. Timestamps are not guaranteed to increase with the version
        // (writers on different clocks), so only the leading run of old events is archived: archiving a later
        // old event past a recent one would leave a gap that a snapshot hides from aggregate loads.
        var hotEvents = await _context.Events
            .IgnoreQueryFilters()
            .Where(e => e.TenantId == tenantId
                     && e.AggregateType == aggregateType
                     && e.AggregateId == aggregateId)
            .OrderBy(e => e.AggregateVersion)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var toArchive = hotEvents.TakeWhile(e => e.Timestamp < cutoff).ToList();

        if (toArchive.Count == 0)
            return new StreamOutcome(0, hotEvents.Any(e => e.Timestamp < cutoff));

        var versionFrom = toArchive[0].AggregateVersion;   // list is already sorted ascending
        var versionTo = toArchive[^1].AggregateVersion;

        // Ensure a snapshot exists at or above versionTo before deleting events.
        // If the snapshot cannot be guaranteed (e.g., aggregate type unresolvable or
        // event deserialization fails), abort this stream to prevent data loss: events
        // would be removed from the hot tier but the aggregate could not be reconstituted.
        var snapshotReady = await EnsureSnapshotAsync(
            tenantId, aggregateType, aggregateId, toArchive, versionTo, ct)
            .ConfigureAwait(false);

        if (!snapshotReady)
        {
            _logger.LogWarning(
                "Skipping archive for stream {AggregateType}/{AggregateId} (tenant {TenantId}): " +
                "could not guarantee a valid snapshot at version {VersionTo}.",
                aggregateType, aggregateId, tenantId, versionTo);
            return new StreamOutcome(0, RemainsEligible: true);
        }

        // Upload archived events to cold storage.
        string blobPath;
        try
        {
            blobPath = await _storage.UploadEventsAsync(
                tenantId, aggregateType, aggregateId,
                versionFrom, versionTo, toArchive, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return new StreamOutcome(0, RemainsEligible: true, ex, UploadFailed: true);
        }

        // Record the archive index entry.
        _context.ArchiveIndexes.Add(new EventArchiveIndex
        {
            TenantId = tenantId,
            StreamId = aggregateId,
            StreamType = aggregateType,
            VersionFrom = versionFrom,
            VersionTo = versionTo,
            EventCount = toArchive.Count,
            BlobPath = blobPath,
            ArchivedAt = DateTimeOffset.UtcNow
        });

        // Delete the archived hot-tier event rows.
        _context.Events.RemoveRange(toArchive);

        await _context.SaveChangesAsync(ct).ConfigureAwait(false);

        _logger.LogDebug(
            "Archived {Count} events (v{From}-v{To}) for {Type}/{Id} → {Path}",
            toArchive.Count, versionFrom, versionTo, aggregateType, aggregateId, blobPath);

        return new StreamOutcome(toArchive.Count, hotEvents.Skip(toArchive.Count).Any(e => e.Timestamp < cutoff));
    }

    /// <summary>
    /// Ensures a snapshot exists at or above <paramref name="requiredVersion"/> before events
    /// are deleted from the hot tier.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> when a valid snapshot is guaranteed; <see langword="false"/> when
    /// the aggregate type cannot be instantiated (stream is skipped, no data is deleted).
    /// Throws if an event type cannot be resolved or deserialized, because proceeding would
    /// produce an incomplete snapshot and corrupt subsequent aggregate loads.
    /// </returns>
    private async Task<bool> EnsureSnapshotAsync(
        Guid tenantId,
        string aggregateType,
        Guid aggregateId,
        List<EventRecord> candidateEvents,
        long requiredVersion,
        CancellationToken ct)
    {
        // Check whether an up-to-date snapshot already exists.
        var existing = await _context.Snapshots
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                s => s.AggregateId == aggregateId && s.TenantId == tenantId, ct)
            .ConfigureAwait(false);

        if (existing is not null && existing.Version >= requiredVersion)
            return true; // Snapshot already covers all events we are about to archive.

        // Instantiate a fresh aggregate.
        var aggregate = _aggregateFactory.Create(aggregateType);
        if (aggregate is null)
        {
            _logger.LogWarning(
                "Cannot create snapshot: aggregate type '{AggregateType}' is not registered with the aggregate factory. " +
                "Register it with DictionaryAggregateFactory.Register<TAggregate>.",
                aggregateType);
            return false;
        }

        // If a previous snapshot exists, restore state from it so we only replay delta events.
        long replayFromVersion = 0;
        if (existing is not null)
        {
            aggregate.RestoreState(existing.Data);
            aggregate.LoadFromSnapshot(existing.Version);
            replayFromVersion = existing.Version;
        }

        // Replay only the events after the previous snapshot boundary.
        // Failing to resolve or deserialize any event is treated as an error: proceeding would
        // persist an incomplete snapshot and corrupt subsequent aggregate loads after archiving.
        foreach (var record in candidateEvents.Where(e => e.AggregateVersion > replayFromVersion))
        {
            var domainEventType = _typeResolver.Resolve(record.EventType);
            if (domainEventType is null)
            {
                _logger.LogError(
                    "Cannot build snapshot for {AggregateType}/{AggregateId}: event type '{EventType}' at version {Version} " +
                    "could not be resolved. Aborting archive for this stream to prevent data loss.",
                    aggregateType, aggregateId, record.EventType, record.AggregateVersion);
                return false;
            }

            var domainEvent = _serializer.Deserialize(record.Data, domainEventType);
            if (domainEvent is null)
            {
                _logger.LogError(
                    "Cannot build snapshot for {AggregateType}/{AggregateId}: failed to deserialize " +
                    "event '{EventType}' at version {Version}. Aborting archive for this stream to prevent data loss.",
                    aggregateType, aggregateId, record.EventType, record.AggregateVersion);
                return false;
            }

            aggregate.LoadFromHistory([domainEvent]);
        }

        string snapshotData;
        try
        {
            snapshotData = aggregate.GetSnapshotData();
        }
        catch (NotSupportedException ex)
        {
            _logger.LogError(ex,
                "Cannot archive {AggregateType}/{AggregateId}: the aggregate does not override GetSnapshotData and RestoreState. " +
                "Its events are kept in the hot tier.",
                aggregateType, aggregateId);
            return false;
        }

        // The events are deleted after this point, so the snapshot must restore the state it was taken from.
        if (!SnapshotRoundTrips(aggregateType, snapshotData))
        {
            _logger.LogError(
                "Cannot archive {AggregateType}/{AggregateId}: the snapshot does not restore its own state " +
                "(RestoreState does not read what GetSnapshotData writes). Its events are kept in the hot tier.",
                aggregateType, aggregateId);
            return false;
        }

        var snapshot = new Snapshot(
            AggregateId: aggregateId,
            TenantId: tenantId,
            AggregateType: aggregateType,
            Version: requiredVersion,
            Data: snapshotData,
            Timestamp: DateTimeOffset.UtcNow);

        if (existing is not null)
            _context.Snapshots.Remove(existing);

        _context.Snapshots.Add(snapshot);
        // SaveChanges is called by the caller after all changes are staged.
        return true;
    }

    /// <summary>
    /// Restores a fresh aggregate from <paramref name="snapshotData"/> and checks that it writes the same data back.
    /// A mismatch means the aggregate's state is not captured by its snapshot, so archiving would lose it.
    /// </summary>
    private bool SnapshotRoundTrips(string aggregateType, string snapshotData)
    {
        var probe = _aggregateFactory.Create(aggregateType);
        if (probe is null)
            return false;

        probe.RestoreState(snapshotData);
        return string.Equals(probe.GetSnapshotData(), snapshotData, StringComparison.Ordinal);
    }

    /// <param name="Archived">The number of events moved to cold storage.</param>
    /// <param name="RemainsEligible">Whether the stream still has old events in the hot tier.</param>
    /// <param name="Error">The failure, when the stream could not be archived.</param>
    /// <param name="UploadFailed">Whether cold storage failed, as opposed to the stream's own data.</param>
    private readonly record struct StreamOutcome(
        int Archived, bool RemainsEligible, Exception? Error = null, bool UploadFailed = false);

    /// <summary>Keeps the totals of one archive run and decides when it ends.</summary>
    private sealed class ArchiveRun(int batchSize, int uploadFailureLimit)
    {
        public int StreamsArchived { get; private set; }
        public long EventsArchived { get; private set; }
        public int Errors { get; private set; }
        public int FailedUploads { get; private set; }
        public int Retained { get; private set; }

        public bool UploadsKeepFailing => FailedUploads >= uploadFailureLimit;

        public bool IsFinished => StreamsArchived >= batchSize || UploadsKeepFailing;

        public void Record(StreamOutcome outcome)
        {
            // A stream that was skipped (no snapshot could be guaranteed) archived nothing and is not counted.
            if (outcome.Archived > 0)
            {
                StreamsArchived++;
                FailedUploads = 0;
            }

            if (outcome.RemainsEligible)
                Retained++;

            if (outcome.Error is not null)
                Errors++;

            if (outcome.UploadFailed)
                FailedUploads++;

            EventsArchived += outcome.Archived;
        }
    }
}
