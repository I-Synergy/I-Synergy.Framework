using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.EntityFramework.Options;
using ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles;
using ISynergy.Framework.EventSourcing.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

[TestClass]
public class EventStoreTests
{
    private TestTenantService _tenantService = null!;
    private EventSourcingDbContext _context = null!;
    private EventStore _store = null!;
    private DictionaryEventTypeResolver _resolver = null!;
    private JsonSourceGeneratedEventSerializer _serializer = null!;

    [TestInitialize]
    [RequiresUnreferencedCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
    [RequiresDynamicCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
    public void Setup()
    {
        _tenantService = new TestTenantService();
        _context = EventSourcingDbContextFactory.Create(_tenantService);
        _resolver = new DictionaryEventTypeResolver(new Dictionary<string, Type>
        {
            [nameof(OrderPlaced)] = typeof(OrderPlaced),
            [nameof(OrderShipped)] = typeof(OrderShipped),
            [nameof(OrderCancelled)] = typeof(OrderCancelled),
        });
        _serializer = new JsonSourceGeneratedEventSerializer(TestEventJsonContext.Default);
        _store = new EventStore(_context, _tenantService, _resolver, _serializer);
    }

    [TestCleanup]
    public void Cleanup() => _context.Dispose();

    // ── AppendEventAsync ──────────────────────────────────────────────────────

    [TestMethod]
    public async Task AppendEventAsync_FirstEvent_ReturnsVersionOne()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();
        var @event = new OrderPlaced(aggregateId, "Alice", 99.99m);

        var version = await _store.AppendEventAsync(
            tenantId, "OrderAggregate", aggregateId, expectedVersion: 0, @event, cancellationToken: TestContext.CancellationToken);

        Assert.AreEqual(1L, version);
    }

    [TestMethod]
    public async Task AppendEventAsync_SecondEvent_ReturnsVersionTwo()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();

        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 99.99m), cancellationToken: TestContext.CancellationToken);

        var version = await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 1,
            new OrderShipped(aggregateId, "TRACK-001"), cancellationToken: TestContext.CancellationToken);

        Assert.AreEqual(2L, version);
    }

    [TestMethod]
    public async Task AppendEventAsync_WrongExpectedVersion_ThrowsInvalidOperationException()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();

        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 99.99m), cancellationToken: TestContext.CancellationToken);

        // expectedVersion = 0 again instead of 1 — concurrency conflict
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 0,
                new OrderShipped(aggregateId, "TRACK-001"), cancellationToken: TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task AppendEventAsync_PersistsCorrectEventRecord()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();
        var @event = new OrderPlaced(aggregateId, "Bob", 200m);

        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 0, @event, cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsForAggregateAsync("OrderAggregate", aggregateId, cancellationToken: TestContext.CancellationToken);
        Assert.HasCount(1, records);

        var record = records[0];
        Assert.AreEqual(tenantId, record.TenantId);
        Assert.AreEqual(aggregateId, record.AggregateId);
        Assert.AreEqual(1L, record.AggregateVersion);
        Assert.AreEqual("OrderAggregate", record.AggregateType);
        Assert.IsNotNull(record.Data);
        Assert.AreEqual("test-user", record.UserId);
    }

    // ── GetEventsForAggregateAsync ────────────────────────────────────────────

    [TestMethod]
    public async Task GetEventsForAggregateAsync_ReturnsEventsInVersionOrder()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();

        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 50m), cancellationToken: TestContext.CancellationToken);
        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 1,
            new OrderShipped(aggregateId, "T1"), cancellationToken: TestContext.CancellationToken);
        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 2,
            new OrderCancelled(aggregateId, "Wrong item"), cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsForAggregateAsync("OrderAggregate", aggregateId, cancellationToken: TestContext.CancellationToken);

        Assert.HasCount(3, records);
        Assert.AreEqual(1L, records[0].AggregateVersion);
        Assert.AreEqual(2L, records[1].AggregateVersion);
        Assert.AreEqual(3L, records[2].AggregateVersion);
    }

    [TestMethod]
    public async Task GetEventsForAggregateAsync_WithFromVersion_ReturnsSubset()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();

        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 50m), cancellationToken: TestContext.CancellationToken);
        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 1,
            new OrderShipped(aggregateId, "T1"), cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsForAggregateAsync("OrderAggregate", aggregateId, fromVersion: 2, TestContext.CancellationToken);

        Assert.HasCount(1, records);
        Assert.AreEqual(2L, records[0].AggregateVersion);
    }

    [TestMethod]
    public async Task GetEventsForAggregateAsync_ScopedToCurrentTenant()
    {
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        var aggregateId = Guid.NewGuid();

        // Write as tenant A
        _tenantService.SetTenant(tenantAId);
        await _store.AppendEventAsync(tenantAId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 50m), cancellationToken: TestContext.CancellationToken);

        // Read as tenant B — should see nothing
        _tenantService.SetTenant(tenantBId);
        var records = await _store.GetEventsForAggregateAsync("OrderAggregate", aggregateId, cancellationToken: TestContext.CancellationToken);

        Assert.IsEmpty(records);
    }

    [TestMethod]
    public async Task GetEventsForAggregateAsync_ReturnsEmpty_WhenNoEventsExist()
    {
        var records = await _store.GetEventsForAggregateAsync("OrderAggregate", Guid.NewGuid(), cancellationToken: TestContext.CancellationToken);

        Assert.IsEmpty(records);
    }

    // ── GetEventsByTypeAsync ──────────────────────────────────────────────────

    [TestMethod]
    public async Task GetEventsByTypeAsync_Typed_ReturnsOnlyEventsOfThatType()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();
        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 99.99m), cancellationToken: TestContext.CancellationToken);
        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 1,
            new OrderShipped(aggregateId, "TRACK-001"), cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsByTypeAsync<OrderPlaced>(cancellationToken: TestContext.CancellationToken);

        Assert.HasCount(1, records);
        Assert.AreEqual(nameof(OrderPlaced), records[0].EventType);
    }

    [TestMethod]
    public async Task GetEventsByTypeAsync_ReturnsMatchingEventType()
    {
        var tenantId = _tenantService.TenantId;
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var placedTypeName = _resolver.GetTypeName(typeof(OrderPlaced));

        await _store.AppendEventAsync(tenantId, "OrderAggregate", id1, 0, new OrderPlaced(id1, "Alice", 50m), cancellationToken: TestContext.CancellationToken);
        await _store.AppendEventAsync(tenantId, "OrderAggregate", id1, 1, new OrderShipped(id1, "T1"), cancellationToken: TestContext.CancellationToken);
        await _store.AppendEventAsync(tenantId, "OrderAggregate", id2, 0, new OrderPlaced(id2, "Bob", 100m), cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsByTypeAsync(placedTypeName, cancellationToken: TestContext.CancellationToken);

        Assert.HasCount(2, records);
        Assert.IsTrue(records.All(r => r.EventType == placedTypeName));
    }

    [TestMethod]
    public async Task GetEventsByTypeAsync_WithDateRange_FiltersCorrectly()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();
        var placedTypeName = _resolver.GetTypeName(typeof(OrderPlaced));

        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 50m), cancellationToken: TestContext.CancellationToken);

        var future = DateTimeOffset.UtcNow.AddHours(1);
        var records = await _store.GetEventsByTypeAsync(placedTypeName, to: DateTimeOffset.UtcNow.AddSeconds(-1), cancellationToken: TestContext.CancellationToken);

        Assert.IsEmpty(records, "Event after 'to' cutoff should be excluded.");
    }

    [TestMethod]
    public async Task GetEventsByTypeAsync_TypedWithFromInThePast_ReturnsTheEvent()
    {
        var aggregateId = Guid.NewGuid();
        await _store.AppendEventAsync(_tenantService.TenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 50m), cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsByTypeAsync<OrderPlaced>(
            from: DateTimeOffset.UtcNow.AddHours(-1), cancellationToken: TestContext.CancellationToken);

        Assert.HasCount(1, records);
    }

    [TestMethod]
    public async Task GetEventsByTypeAsync_TypedWithFromInTheFuture_ExcludesTheEvent()
    {
        var aggregateId = Guid.NewGuid();
        await _store.AppendEventAsync(_tenantService.TenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 50m), cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsByTypeAsync<OrderPlaced>(
            from: DateTimeOffset.UtcNow.AddHours(1), cancellationToken: TestContext.CancellationToken);

        Assert.IsEmpty(records);
    }

    [TestMethod]
    public async Task GetEventsByTypeAsync_TypedWithToInTheFuture_ReturnsTheEvent()
    {
        var aggregateId = Guid.NewGuid();
        await _store.AppendEventAsync(_tenantService.TenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 50m), cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsByTypeAsync<OrderPlaced>(
            to: DateTimeOffset.UtcNow.AddHours(1), cancellationToken: TestContext.CancellationToken);

        Assert.HasCount(1, records);
    }

    [TestMethod]
    public async Task GetEventsByTypeAsync_TypedWithToInThePast_ExcludesTheEvent()
    {
        var aggregateId = Guid.NewGuid();
        await _store.AppendEventAsync(_tenantService.TenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 50m), cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsByTypeAsync<OrderPlaced>(
            to: DateTimeOffset.UtcNow.AddHours(-1), cancellationToken: TestContext.CancellationToken);

        Assert.IsEmpty(records);
    }

    [TestMethod]
    public async Task GetEventsByTypeAsync_TypedWithRangeAroundNow_ReturnsOnlyEventsOfThatType()
    {
        var aggregateId = Guid.NewGuid();
        await _store.AppendEventAsync(_tenantService.TenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 50m), cancellationToken: TestContext.CancellationToken);
        await _store.AppendEventAsync(_tenantService.TenantId, "OrderAggregate", aggregateId, 1,
            new OrderShipped(aggregateId, "TRACK-001"), cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsByTypeAsync<OrderShipped>(
            from: DateTimeOffset.UtcNow.AddHours(-1),
            to: DateTimeOffset.UtcNow.AddHours(1),
            cancellationToken: TestContext.CancellationToken);

        Assert.HasCount(1, records);
        Assert.AreEqual(_resolver.GetTypeName(typeof(OrderShipped)), records[0].EventType);
    }

    // ── GetEventsSinceAsync ───────────────────────────────────────────────────

    [TestMethod]
    public async Task GetEventsSinceAsync_ReturnsEventsAfterTimestamp()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();
        var before = DateTimeOffset.UtcNow;

        await _store.AppendEventAsync(tenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 50m), cancellationToken: TestContext.CancellationToken);

        var records = await _store.GetEventsSinceAsync(before, TestContext.CancellationToken);

        Assert.IsGreaterThanOrEqualTo(1, records.Count);
    }

    // ── Snapshot ──────────────────────────────────────────────────────────────

    [TestMethod]
    public async Task GetSnapshotAsync_ReturnsNull_WhenNoSnapshotExists()
    {
        var snapshot = await _store.GetSnapshotAsync(Guid.NewGuid(), TestContext.CancellationToken);

        Assert.IsNull(snapshot);
    }

    [TestMethod]
    public async Task SaveSnapshotAsync_AndGet_ReturnsSavedSnapshot()
    {
        var aggregateId = Guid.NewGuid();
        var snapshot = new Models.Snapshot(
            aggregateId, _tenantService.TenantId, "OrderAggregate", 5L,
            """{"customerName":"Alice","total":100}""", DateTimeOffset.UtcNow);

        await _store.SaveSnapshotAsync(snapshot, TestContext.CancellationToken);
        var loaded = await _store.GetSnapshotAsync(aggregateId, TestContext.CancellationToken);

        Assert.IsNotNull(loaded);
        Assert.AreEqual(aggregateId, loaded.AggregateId);
        Assert.AreEqual(5L, loaded.Version);
    }

    [TestMethod]
    public async Task SaveSnapshotAsync_Upsert_ReplacesExistingSnapshot()
    {
        var aggregateId = Guid.NewGuid();
        var tenantId = _tenantService.TenantId;

        var first = new Models.Snapshot(aggregateId, tenantId, "OrderAggregate", 3L, "{}", DateTimeOffset.UtcNow);
        await _store.SaveSnapshotAsync(first, TestContext.CancellationToken);

        var second = new Models.Snapshot(aggregateId, tenantId, "OrderAggregate", 7L, "{\"updated\":true}", DateTimeOffset.UtcNow);
        await _store.SaveSnapshotAsync(second, TestContext.CancellationToken);

        var loaded = await _store.GetSnapshotAsync(aggregateId, TestContext.CancellationToken);
        Assert.IsNotNull(loaded);
        Assert.AreEqual(7L, loaded.Version);
    }

    [TestMethod]
    public async Task GetSnapshotAsync_ScopedToCurrentTenant()
    {
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        var aggregateId = Guid.NewGuid();

        _tenantService.SetTenant(tenantAId);
        await _store.SaveSnapshotAsync(
            new Models.Snapshot(aggregateId, tenantAId, "OrderAggregate", 5L, "{}", DateTimeOffset.UtcNow), TestContext.CancellationToken);

        _tenantService.SetTenant(tenantBId);
        var snapshot = await _store.GetSnapshotAsync(aggregateId, TestContext.CancellationToken);

        Assert.IsNull(snapshot, "Snapshot from tenant A should not be visible to tenant B.");
    }

    // ── AppendEventAsync snapshot-fallback ────────────────────────────────────

    [TestMethod]
    public async Task AppendEventAsync_WithSnapshotButNoHotEvents_UsesSnapshotVersionForConcurrencyCheck()
    {
        // Arrange: simulate a fully archived aggregate — snapshot exists but no hot events.
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();
        const long snapshotVersion = 3L;

        await _store.SaveSnapshotAsync(new Models.Snapshot(
            aggregateId, tenantId, "OrderAggregate", snapshotVersion,
            "{}", DateTimeOffset.UtcNow), TestContext.CancellationToken);

        // Act: append a new event with expectedVersion = snapshotVersion
        var newVersion = await _store.AppendEventAsync(
            tenantId, "OrderAggregate", aggregateId, snapshotVersion,
            new OrderPlaced(aggregateId, "Alice", 99m), cancellationToken: TestContext.CancellationToken);

        // Assert: event is stored as version snapshotVersion + 1
        Assert.AreEqual(snapshotVersion + 1, newVersion);
    }

    [TestMethod]
    public async Task AppendEventAsync_WithSnapshotButNoHotEvents_ThrowsOnWrongExpectedVersion()
    {
        // Arrange: snapshot at version 3, no hot events.
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();

        await _store.SaveSnapshotAsync(new Models.Snapshot(
            aggregateId, tenantId, "OrderAggregate", 3L,
            "{}", DateTimeOffset.UtcNow), TestContext.CancellationToken);

        // Act & Assert: using expectedVersion = 0 should fail because current version is 3.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _store.AppendEventAsync(
                tenantId, "OrderAggregate", aggregateId, expectedVersion: 0,
                new OrderPlaced(aggregateId, "Bob", 50m), cancellationToken: TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task SaveSnapshotAsync_OtherTenantSnapshot_DoesNotReplaceTheCurrentTenantsSnapshot()
    {
        var aggregateId = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        _context.Snapshots.Add(new Models.Snapshot(aggregateId, _tenantService.TenantId, "OrderAggregate", 1L, "current", DateTimeOffset.UtcNow));
        await _context.SaveChangesAsync(TestContext.CancellationToken);

        using (EventSourcingSystemScope.Begin("test: write for a second tenant"))
        {
            await _store.SaveSnapshotAsync(
                new Models.Snapshot(aggregateId, otherTenant, "OrderAggregate", 2L, "other", DateTimeOffset.UtcNow),
                TestContext.CancellationToken);
        }

        var rows = await _context.Snapshots.IgnoreQueryFilters().Where(s => s.AggregateId == aggregateId).ToListAsync(TestContext.CancellationToken);
        Assert.HasCount(2, rows);
        Assert.AreEqual("current", rows.Single(s => s.TenantId == _tenantService.TenantId).Data);
        Assert.AreEqual("other", rows.Single(s => s.TenantId == otherTenant).Data);
    }

    [TestMethod]
    public async Task SaveSnapshotAsync_OlderThanTheStoredSnapshot_ThrowsAndKeepsTheStoredOne()
    {
        var aggregateId = Guid.NewGuid();
        await _store.SaveSnapshotAsync(
            new Models.Snapshot(aggregateId, _tenantService.TenantId, "OrderAggregate", 5L, "newer", DateTimeOffset.UtcNow),
            TestContext.CancellationToken);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            _store.SaveSnapshotAsync(
                new Models.Snapshot(aggregateId, _tenantService.TenantId, "OrderAggregate", 3L, "older", DateTimeOffset.UtcNow),
                TestContext.CancellationToken));

        var stored = await _store.GetSnapshotAsync(aggregateId, TestContext.CancellationToken);
        Assert.AreEqual(5L, stored!.Version);
        Assert.AreEqual("newer", stored.Data);
    }

    // ── AppendEventsAsync ─────────────────────────────────────────────────────

    [TestMethod]
    public async Task AppendEventsAsync_SeveralEvents_WritesAllOfThemAndReturnsTheLastVersion()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();

        var version = await _store.AppendEventsAsync(
            tenantId, "OrderAggregate", aggregateId, 0,
            [new OrderPlaced(aggregateId, "Alice", 10m), new OrderShipped(aggregateId, "TRACK-1")],
            TestContext.CancellationToken);

        Assert.AreEqual(2L, version);
        var rows = await _context.Events.IgnoreQueryFilters().OrderBy(e => e.AggregateVersion).ToListAsync(TestContext.CancellationToken);
        Assert.AreSequenceEqual(new long[] { 1, 2 }, rows.Select(r => r.AggregateVersion));
    }

    [TestMethod]
    public async Task AppendEventsAsync_WrongExpectedVersion_ThrowsAndWritesNothing()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            _store.AppendEventsAsync(
                tenantId, "OrderAggregate", aggregateId, 3,
                [new OrderPlaced(aggregateId, "Alice", 10m)],
                TestContext.CancellationToken));

        Assert.IsFalse(await _context.Events.IgnoreQueryFilters().AnyAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task AppendEventsAsync_SaveFails_DetachesTheRejectedRecords()
    {
        var tenantId = _tenantService.TenantId;
        var aggregateId = Guid.NewGuid();
        var @event = new OrderPlaced(aggregateId, "Alice", 10m);
        // A row with the same key is already stored for another aggregate, so the save is rejected.
        _context.Events.Add(new EventRecord(@event.EventId, tenantId, "OrderAggregate", Guid.NewGuid(), 1,
            nameof(OrderPlaced), "{}", null, DateTimeOffset.UtcNow, null, EventRecordTypes.DomainEvent));
        await _context.SaveChangesAsync(TestContext.CancellationToken);
        _context.ChangeTracker.Clear();

        // The in-memory provider reports a duplicate key as ArgumentException rather than DbUpdateException.
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _store.AppendEventsAsync(tenantId, "OrderAggregate", aggregateId, 0, [@event], TestContext.CancellationToken));

        // The rejected record must not be resent by a later save on the same context.
        Assert.AreEqual(0, _context.ChangeTracker.Entries<EventRecord>().Count(e => e.State == EntityState.Added));
    }

    public TestContext TestContext { get; set; }
}
