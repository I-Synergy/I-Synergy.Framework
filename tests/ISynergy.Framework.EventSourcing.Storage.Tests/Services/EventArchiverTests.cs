using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json.Serialization;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.EntityFramework;
using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.Events;
using ISynergy.Framework.EventSourcing.Models;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;
using ISynergy.Framework.EventSourcing.Storage.Configuration;
using ISynergy.Framework.EventSourcing.Storage.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.EventSourcing.Storage.Tests.Services;

internal sealed record Deposited(Guid AccountId, decimal Amount) : DomainEventBase;

[JsonSerializable(typeof(Deposited))]
internal sealed partial class ArchiverEventJsonContext : JsonSerializerContext
{
}

/// <summary>An aggregate whose snapshot is its balance, so a snapshot shows exactly which events were replayed.</summary>
public class LedgerAggregate : AggregateRoot<Guid>
{
    public decimal Balance { get; private set; }

    protected override void When(IDomainEvent @event)
    {
        if (@event is Deposited deposited)
        {
            Id = deposited.AccountId;
            Balance += deposited.Amount;
        }
    }

    public override string GetSnapshotData() => Balance.ToString(CultureInfo.InvariantCulture);

    public override void RestoreState(string json) => Balance = decimal.Parse(json, CultureInfo.InvariantCulture);
}

/// <summary>An aggregate that writes its state but cannot read it back: its snapshot does not round-trip.</summary>
public sealed class WriteOnlyLedgerAggregate : LedgerAggregate
{
    public override void RestoreState(string json)
    {
    }
}

/// <summary>An aggregate that overrides neither snapshot method, so its state cannot be archived.</summary>
public sealed class PlainAggregate : AggregateRoot<Guid>
{
    protected override void When(IDomainEvent @event)
    {
        if (@event is Deposited deposited)
            Id = deposited.AccountId;
    }
}

[TestClass]
public class EventArchiverTests
{
    private const string AggregateType = nameof(LedgerAggregate);

    private sealed class FixedTenantService(Guid tenantId) : ITenantService
    {
        public Guid TenantId { get; private set; } = tenantId;
        public string UserName { get; private set; } = "tester";

        public void SetTenant(Guid tenantId) => TenantId = tenantId;

        public void SetTenant(Guid tenantId, string username)
        {
            TenantId = tenantId;
            UserName = username;
        }
    }

    private sealed record Upload(Guid TenantId, string StreamType, Guid StreamId, long VersionFrom, long VersionTo, IReadOnlyList<EventRecord> Events);

    private sealed class RecordingArchiveStorage : IEventArchiveStorage
    {
        public List<Upload> Uploads { get; } = [];

        public Func<Guid, bool> FailForStream { get; set; } = _ => false;

        public Action? BeforeUpload { get; set; }

        public Task<string> UploadEventsAsync(
            Guid tenantId, string streamType, Guid streamId, long versionFrom, long versionTo,
            IReadOnlyList<EventRecord> events, CancellationToken ct = default)
        {
            BeforeUpload?.Invoke();
            ct.ThrowIfCancellationRequested();

            if (FailForStream(streamId))
                throw new IOException("Cold storage is unavailable.");

            Uploads.Add(new Upload(tenantId, streamType, streamId, versionFrom, versionTo, events.ToList()));
            return Task.FromResult($"archive/{tenantId}/{streamId}/{versionFrom}-{versionTo}.json");
        }

        public Task<IReadOnlyList<EventRecord>> DownloadEventsAsync(Guid tenantId, string storagePath, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private readonly Guid _tenantId = Guid.NewGuid();
    private EventSourcingDbContext _context = null!;
    private RecordingArchiveStorage _storage = null!;
    private JsonSourceGeneratedEventSerializer _serializer = null!;
    private DictionaryEventTypeResolver _resolver = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    [RequiresUnreferencedCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
    [RequiresDynamicCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
    public void Setup()
    {
        _context = new EventSourcingDbContext(
            new DbContextOptionsBuilder<EventSourcingDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options,
            new FixedTenantService(_tenantId));
        _storage = new RecordingArchiveStorage();
        _serializer = new JsonSourceGeneratedEventSerializer(ArchiverEventJsonContext.Default);
        _resolver = new DictionaryEventTypeResolver(new Dictionary<string, Type> { [nameof(Deposited)] = typeof(Deposited) });
    }

    [TestCleanup]
    public void Cleanup() => _context.Dispose();

    private EventArchiver CreateArchiver(
        int retentionDays = 30,
        int batchSize = 100,
        bool registerAggregate = true,
        IEventTypeResolver? resolver = null)
    {
        var factories = new Dictionary<string, Func<AggregateRoot<Guid>>>();
        if (registerAggregate)
        {
            DictionaryAggregateFactory.Register<LedgerAggregate>(factories);
            DictionaryAggregateFactory.Register<WriteOnlyLedgerAggregate>(factories);
            DictionaryAggregateFactory.Register<PlainAggregate>(factories);
        }

        return new EventArchiver(
            _context,
            _storage,
            resolver ?? _resolver,
            _serializer,
            Options.Create(new EventArchiveSettings { RetentionDays = retentionDays, BatchSize = batchSize }),
            new DictionaryAggregateFactory(factories),
            NullLogger<EventArchiver>.Instance);
    }

    private EventRecord NewEvent(
        Guid aggregateId, long version, decimal amount, DateTimeOffset timestamp,
        Guid? tenantId = null, string? data = null, string? aggregateType = null) =>
        new(
            Guid.NewGuid(),
            tenantId ?? _tenantId,
            aggregateType ?? AggregateType,
            aggregateId,
            version,
            nameof(Deposited),
            data ?? _serializer.Serialize(new Deposited(aggregateId, amount)),
            null,
            timestamp,
            null);

    private async Task SeedAsync(params EventRecord[] records)
    {
        _context.Events.AddRange(records);
        await _context.SaveChangesAsync(TestContext.CancellationToken);
    }

    private static DateTimeOffset Old => DateTimeOffset.UtcNow.AddDays(-90);

    private static DateTimeOffset Recent => DateTimeOffset.UtcNow.AddDays(-1);

    // ------------------------------------------------------------------ //
    // Nothing to archive
    // ------------------------------------------------------------------ //

    [TestMethod]
    public async Task ArchiveOldEventsAsync_NoEventsOlderThanRetention_ReturnsEmptyResultAndUploadsNothing()
    {
        var aggregateId = Guid.NewGuid();
        await SeedAsync(NewEvent(aggregateId, 1, 10m, Recent));

        var result = await CreateArchiver().ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(0, 0, 0), result);
        Assert.IsEmpty(_storage.Uploads);
        Assert.AreEqual(1, await _context.Events.IgnoreQueryFilters().CountAsync(TestContext.CancellationToken));
    }

    // ------------------------------------------------------------------ //
    // Archiving a stream
    // ------------------------------------------------------------------ //

    [TestMethod]
    public async Task ArchiveOldEventsAsync_OldEvents_UploadsThemSnapshotsTheAggregateAndRemovesThemFromTheHotTier()
    {
        var aggregateId = Guid.NewGuid();
        await SeedAsync(
            NewEvent(aggregateId, 1, 10m, Old),
            NewEvent(aggregateId, 2, 20m, Old),
            NewEvent(aggregateId, 3, 30m, Old),
            NewEvent(aggregateId, 4, 40m, Recent));

        var result = await CreateArchiver().ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(1, 3, 0), result);

        var upload = _storage.Uploads.Single();
        Assert.AreEqual(_tenantId, upload.TenantId);
        Assert.AreEqual(AggregateType, upload.StreamType);
        Assert.AreEqual(1L, upload.VersionFrom);
        Assert.AreEqual(3L, upload.VersionTo);
        Assert.AreSequenceEqual(new long[] { 1, 2, 3 }, upload.Events.Select(e => e.AggregateVersion));

        var remaining = await _context.Events.IgnoreQueryFilters().ToListAsync(TestContext.CancellationToken);
        Assert.AreEqual(4L, remaining.Single().AggregateVersion);

        var snapshot = await _context.Snapshots.IgnoreQueryFilters().SingleAsync(TestContext.CancellationToken);
        Assert.AreEqual(aggregateId, snapshot.AggregateId);
        Assert.AreEqual(3L, snapshot.Version);
        Assert.AreEqual("60", snapshot.Data);

        var index = await _context.ArchiveIndexes.IgnoreQueryFilters().SingleAsync(TestContext.CancellationToken);
        Assert.AreEqual(aggregateId, index.StreamId);
        Assert.AreEqual(AggregateType, index.StreamType);
        Assert.AreEqual(1L, index.VersionFrom);
        Assert.AreEqual(3L, index.VersionTo);
        Assert.AreEqual(3, index.EventCount);
        Assert.AreEqual($"archive/{_tenantId}/{aggregateId}/1-3.json", index.BlobPath);
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_StreamOfAnotherTenant_IsArchivedToo()
    {
        var otherTenant = Guid.NewGuid();
        var aggregateId = Guid.NewGuid();
        await SeedAsync(NewEvent(aggregateId, 1, 10m, Old, otherTenant));

        var result = await CreateArchiver().ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(1, 1, 0), result);
        Assert.AreEqual(otherTenant, _storage.Uploads.Single().TenantId);
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_MoreStreamsThanTheBatchSize_ArchivesOneBatchPerRun()
    {
        await SeedAsync(
            NewEvent(Guid.NewGuid(), 1, 10m, Old),
            NewEvent(Guid.NewGuid(), 1, 10m, Old),
            NewEvent(Guid.NewGuid(), 1, 10m, Old));
        var archiver = CreateArchiver(batchSize: 2);

        var first = await archiver.ArchiveOldEventsAsync(TestContext.CancellationToken);
        var second = await archiver.ArchiveOldEventsAsync(TestContext.CancellationToken);
        var third = await archiver.ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(2, first.StreamsArchived);
        Assert.AreEqual(1, second.StreamsArchived);
        Assert.AreEqual(0, third.StreamsArchived);
        Assert.HasCount(3, _storage.Uploads);
    }

    // ------------------------------------------------------------------ //
    // Existing snapshots
    // ------------------------------------------------------------------ //

    [TestMethod]
    public async Task ArchiveOldEventsAsync_SnapshotAlreadyCoversTheEvents_ArchivesWithoutTouchingTheSnapshot()
    {
        var aggregateId = Guid.NewGuid();
        await SeedAsync(NewEvent(aggregateId, 1, 10m, Old), NewEvent(aggregateId, 2, 20m, Old));
        var existing = new Snapshot(aggregateId, _tenantId, AggregateType, 2, "999", DateTimeOffset.UtcNow);
        _context.Snapshots.Add(existing);
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        // The aggregate is not registered: it is not needed because the snapshot is already up to date.
        var result = await CreateArchiver(registerAggregate: false).ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(1, 2, 0), result);
        var snapshot = await _context.Snapshots.IgnoreQueryFilters().SingleAsync(TestContext.CancellationToken);
        Assert.AreEqual("999", snapshot.Data);
        Assert.AreEqual(2L, snapshot.Version);
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_OlderSnapshotExists_ReplacesItByReplayingOnlyTheNewerEvents()
    {
        var aggregateId = Guid.NewGuid();
        await SeedAsync(
            NewEvent(aggregateId, 1, 10m, Old),
            NewEvent(aggregateId, 2, 20m, Old),
            NewEvent(aggregateId, 3, 30m, Old));
        _context.Snapshots.Add(new Snapshot(aggregateId, _tenantId, AggregateType, 2, "100", DateTimeOffset.UtcNow));
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        var result = await CreateArchiver().ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(1, 3, 0), result);
        var snapshot = await _context.Snapshots.IgnoreQueryFilters().SingleAsync(TestContext.CancellationToken);
        Assert.AreEqual(3L, snapshot.Version);
        Assert.AreEqual("130", snapshot.Data);
    }

    // ------------------------------------------------------------------ //
    // Streams that cannot be snapshotted are left alone
    // ------------------------------------------------------------------ //

    [TestMethod]
    public async Task ArchiveOldEventsAsync_AggregateTypeNotRegistered_KeepsTheEventsAndDoesNotCountTheStream()
    {
        var aggregateId = Guid.NewGuid();
        await SeedAsync(NewEvent(aggregateId, 1, 10m, Old));

        var result = await CreateArchiver(registerAggregate: false).ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(0, 0, 0), result);
        Assert.IsEmpty(_storage.Uploads);
        Assert.AreEqual(1, await _context.Events.IgnoreQueryFilters().CountAsync(TestContext.CancellationToken));
        Assert.IsFalse(await _context.Snapshots.IgnoreQueryFilters().AnyAsync(TestContext.CancellationToken));
        Assert.IsFalse(await _context.ArchiveIndexes.IgnoreQueryFilters().AnyAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_EventTypeCannotBeResolved_KeepsTheEventsAndWritesNoSnapshot()
    {
        var aggregateId = Guid.NewGuid();
        await SeedAsync(NewEvent(aggregateId, 1, 10m, Old));
        var emptyResolver = new DictionaryEventTypeResolver(new Dictionary<string, Type>());

        var result = await CreateArchiver(resolver: emptyResolver).ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(0, 0, 0), result);
        Assert.IsEmpty(_storage.Uploads);
        Assert.AreEqual(1, await _context.Events.IgnoreQueryFilters().CountAsync(TestContext.CancellationToken));
        Assert.IsFalse(await _context.Snapshots.IgnoreQueryFilters().AnyAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_EventDataCannotBeDeserialized_KeepsTheEventsAndWritesNoSnapshot()
    {
        var aggregateId = Guid.NewGuid();
        await SeedAsync(NewEvent(aggregateId, 1, 10m, Old, data: "null"));

        var result = await CreateArchiver().ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(0, 0, 0), result);
        Assert.IsEmpty(_storage.Uploads);
        Assert.AreEqual(1, await _context.Events.IgnoreQueryFilters().CountAsync(TestContext.CancellationToken));
        Assert.IsFalse(await _context.Snapshots.IgnoreQueryFilters().AnyAsync(TestContext.CancellationToken));
    }

    // ------------------------------------------------------------------ //
    // Failures
    // ------------------------------------------------------------------ //

    [TestMethod]
    public async Task ArchiveOldEventsAsync_MoreNonArchivableStreamsThanTheBatchSize_StillArchivesTheOthers()
    {
        var first = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var second = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var failing = Guid.Parse("00000000-0000-0000-0000-000000000003");
        var healthy = Guid.Parse("00000000-0000-0000-0000-000000000004");
        await SeedAsync(
            NewEvent(first, 1, 10m, Old, aggregateType: nameof(PlainAggregate)),
            NewEvent(second, 1, 10m, Old, aggregateType: nameof(PlainAggregate)),
            NewEvent(failing, 1, 10m, Old, data: "not json"),
            NewEvent(healthy, 1, 20m, Old));

        var result = await CreateArchiver(batchSize: 2).ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(1, result.StreamsArchived);
        Assert.AreEqual(healthy, _storage.Uploads.Single().StreamId);
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_UploadFailsForOneStream_CountsTheErrorAndStillArchivesTheOthers()
    {
        var failing = Guid.NewGuid();
        var healthy = Guid.NewGuid();
        await SeedAsync(NewEvent(failing, 1, 10m, Old), NewEvent(healthy, 1, 20m, Old));
        _storage.FailForStream = id => id == failing;

        var result = await CreateArchiver().ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(1, 1, 1), result);
        Assert.AreEqual(healthy, _storage.Uploads.Single().StreamId);
        var remaining = await _context.Events.IgnoreQueryFilters().SingleAsync(TestContext.CancellationToken);
        Assert.AreEqual(failing, remaining.AggregateId);
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_UploadFailsForOneStream_DoesNotCommitItsSnapshot()
    {
        // The failing stream sorts first, so its staged snapshot would be saved by the next stream's SaveChanges.
        var failing = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var healthy = Guid.Parse("00000000-0000-0000-0000-000000000002");
        await SeedAsync(NewEvent(failing, 1, 10m, Old), NewEvent(healthy, 1, 20m, Old));
        _storage.FailForStream = id => id == failing;

        await CreateArchiver().ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.IsFalse(await _context.Snapshots.IgnoreQueryFilters().AnyAsync(s => s.AggregateId == failing, TestContext.CancellationToken));
        Assert.IsTrue(await _context.Snapshots.IgnoreQueryFilters().AnyAsync(s => s.AggregateId == healthy, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_Cancelled_ThrowsInsteadOfCountingAnError()
    {
        using var cts = new CancellationTokenSource();
        await SeedAsync(NewEvent(Guid.NewGuid(), 1, 10m, Old));
        _storage.BeforeUpload = () => cts.Cancel();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            CreateArchiver().ArchiveOldEventsAsync(cts.Token));
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_OutOfOrderTimestamps_ArchivesOnlyTheContiguousPrefix()
    {
        // Version 2 is recent, so version 3 must stay hot: a snapshot at 3 would hide version 2 from loads.
        var aggregateId = Guid.NewGuid();
        await SeedAsync(
            NewEvent(aggregateId, 1, 10m, Old),
            NewEvent(aggregateId, 2, 20m, Recent),
            NewEvent(aggregateId, 3, 30m, Old));

        var result = await CreateArchiver().ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(1, 1, 0), result);
        var upload = _storage.Uploads.Single();
        Assert.AreEqual(1L, upload.VersionFrom);
        Assert.AreEqual(1L, upload.VersionTo);
        Assert.AreSequenceEqual(new long[] { 2, 3 }, (await _context.Events.IgnoreQueryFilters().OrderBy(e => e.AggregateVersion).ToListAsync(TestContext.CancellationToken)).Select(e => e.AggregateVersion));
        Assert.AreEqual("10", (await _context.Snapshots.IgnoreQueryFilters().SingleAsync(TestContext.CancellationToken)).Data);
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_AggregateDoesNotOverrideSnapshotState_KeepsTheEventsAndWritesNoSnapshot()
    {
        var aggregateId = Guid.NewGuid();
        await SeedAsync(NewEvent(aggregateId, 1, 10m, Old, aggregateType: nameof(PlainAggregate)));

        var result = await CreateArchiver().ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(0, 0, 0), result);
        Assert.IsEmpty(_storage.Uploads);
        Assert.AreEqual(1, await _context.Events.IgnoreQueryFilters().CountAsync(TestContext.CancellationToken));
        Assert.IsFalse(await _context.Snapshots.IgnoreQueryFilters().AnyAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ArchiveOldEventsAsync_SnapshotDoesNotRestoreItsOwnState_KeepsTheEvents()
    {
        var aggregateId = Guid.NewGuid();
        await SeedAsync(NewEvent(aggregateId, 1, 10m, Old, aggregateType: nameof(WriteOnlyLedgerAggregate)));

        var result = await CreateArchiver().ArchiveOldEventsAsync(TestContext.CancellationToken);

        Assert.AreEqual(new EventArchiveResult(0, 0, 0), result);
        Assert.IsEmpty(_storage.Uploads);
        Assert.AreEqual(1, await _context.Events.IgnoreQueryFilters().CountAsync(TestContext.CancellationToken));
    }
}
