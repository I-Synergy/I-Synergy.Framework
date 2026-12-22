using ISynergy.Framework.EventSourcing.Abstractions.Aggregates;
using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles;
using ISynergy.Framework.EventSourcing.Models;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

[TestClass]
public class AggregateRepositoryTests
{
    private TestTenantService _tenantService = null!;
    private EventSourcingDbContext _context = null!;
    private EventStore _store = null!;
    private DictionaryEventTypeResolver _resolver = null!;
    private JsonSourceGeneratedEventSerializer _serializer = null!;
    private AggregateRepository<OrderAggregate, Guid> _repository = null!;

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
        _repository = new AggregateRepository<OrderAggregate, Guid>(_store, _tenantService, _resolver, _serializer);
    }

    [TestCleanup]
    public void Cleanup() => _context.Dispose();

    /// <summary>Delegates to the real store and counts single-event appends, so a batch save can be told apart.</summary>
    private sealed class CountingEventStore(IEventStore inner) : IEventStore
    {
        public int SingleAppends { get; private set; }
        public int BatchAppends { get; private set; }

        public Task<long> AppendEventAsync(Guid tenantId, string aggregateType, Guid aggregateId, long expectedVersion, IDomainEvent @event, string? metadataJson = null, CancellationToken cancellationToken = default)
        {
            SingleAppends++;
            return inner.AppendEventAsync(tenantId, aggregateType, aggregateId, expectedVersion, @event, metadataJson, cancellationToken);
        }

        public Task<long> AppendEventsAsync(Guid tenantId, string aggregateType, Guid aggregateId, long expectedVersion, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
        {
            BatchAppends++;
            return inner.AppendEventsAsync(tenantId, aggregateType, aggregateId, expectedVersion, events, cancellationToken);
        }

        public Task<List<EventRecord>> GetEventsForAggregateAsync(string aggregateType, Guid aggregateId, long? fromVersion = null, CancellationToken cancellationToken = default) =>
            inner.GetEventsForAggregateAsync(aggregateType, aggregateId, fromVersion, cancellationToken);

        public Task<List<EventRecord>> GetEventsByTypeAsync(string eventType, DateTimeOffset? from = null, DateTimeOffset? to = null, CancellationToken cancellationToken = default) =>
            inner.GetEventsByTypeAsync(eventType, from, to, cancellationToken);

        public Task<List<EventRecord>> GetEventsByTypeAsync<TEvent>(DateTimeOffset? from = null, DateTimeOffset? to = null, CancellationToken cancellationToken = default)
            where TEvent : IDomainEvent =>
            inner.GetEventsByTypeAsync<TEvent>(from, to, cancellationToken);

        public Task<List<EventRecord>> GetEventsSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default) =>
            inner.GetEventsSinceAsync(since, cancellationToken);

        public Task<Snapshot?> GetSnapshotAsync(Guid aggregateId, CancellationToken cancellationToken = default) =>
            inner.GetSnapshotAsync(aggregateId, cancellationToken);

        public Task SaveSnapshotAsync(Snapshot snapshot, CancellationToken cancellationToken = default) =>
            inner.SaveSnapshotAsync(snapshot, cancellationToken);
    }

    /// <summary>Records every log entry so a test can assert on the level and that a message was written.</summary>
    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Levels.Add(logLevel);
    }

    [TestMethod]
    public async Task SaveAsync_SeveralEvents_AppendsThemInOneBatch()
    {
        var counting = new CountingEventStore(_store);
        var repository = new AggregateRepository<OrderAggregate, Guid>(counting, _tenantService, _resolver, _serializer);
        var order = new OrderAggregate();
        var orderId = Guid.NewGuid();
        order.Place(orderId, "Alice", 10m);
        order.Ship("TRACK-1");

        await repository.SaveAsync(order, TestContext.CancellationToken);

        Assert.AreEqual(1, counting.BatchAppends);
        Assert.AreEqual(0, counting.SingleAppends);
        var loaded = await _repository.LoadAsync(orderId, TestContext.CancellationToken);
        Assert.AreEqual("TRACK-1", loaded!.TrackingNumber);
    }

    [TestMethod]
    public async Task LoadAsync_UnknownEventType_SkipsTheEventAndLogsAWarning()
    {
        var orderId = Guid.NewGuid();
        _context.Events.Add(new EventRecord(
            Guid.NewGuid(), _tenantService.TenantId, "OrderAggregate", orderId, 1, "Removed.Event", "{}", null,
            DateTimeOffset.UtcNow, null, EventRecordTypes.DomainEvent));
        await _context.SaveChangesAsync(TestContext.CancellationToken);
        var logger = new RecordingLogger<AggregateRepository<OrderAggregate, Guid>>();
        var repository = new AggregateRepository<OrderAggregate, Guid>(_store, _tenantService, _resolver, _serializer, logger);

        var loaded = await repository.LoadAsync(orderId, TestContext.CancellationToken);

        Assert.IsNotNull(loaded);
        Assert.AreEqual(0L, loaded.Version);
        Assert.Contains(LogLevel.Warning, logger.Levels);
    }

    // ── LoadAsync ─────────────────────────────────────────────────────────────

    [TestMethod]
    public async Task LoadAsync_ReturnsNull_WhenNoEventsExist()
    {
        var result = await _repository.LoadAsync(Guid.NewGuid(), TestContext.CancellationToken);

        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task LoadAsync_ReturnsHydratedAggregate_AfterSave()
    {
        var orderId = Guid.NewGuid();
        var order = new OrderAggregate();
        order.Place(orderId, "Alice", 150m);

        await _repository.SaveAsync(order, TestContext.CancellationToken);

        var loaded = await _repository.LoadAsync(orderId, TestContext.CancellationToken);

        Assert.IsNotNull(loaded);
        Assert.AreEqual(orderId, loaded.Id);
        Assert.AreEqual("Alice", loaded.CustomerName);
        Assert.AreEqual(150m, loaded.Total);
        Assert.IsFalse(loaded.IsCancelled);
    }

    [TestMethod]
    public async Task LoadAsync_ReappliesMultipleEvents_InOrder()
    {
        var orderId = Guid.NewGuid();
        var order = new OrderAggregate();
        order.Place(orderId, "Bob", 200m);
        order.Ship("TRACK-XYZ");

        await _repository.SaveAsync(order, TestContext.CancellationToken);

        var loaded = await _repository.LoadAsync(orderId, TestContext.CancellationToken);

        Assert.IsNotNull(loaded);
        Assert.AreEqual("TRACK-XYZ", loaded.TrackingNumber);
    }

    [TestMethod]
    public async Task LoadAsync_ReflectsLatestState_AfterMultipleSaves()
    {
        var orderId = Guid.NewGuid();

        // First save: place
        var order = new OrderAggregate();
        order.Place(orderId, "Carol", 75m);
        await _repository.SaveAsync(order, TestContext.CancellationToken);

        // Second save: ship (reload then apply)
        var reloaded = await _repository.LoadAsync(orderId, TestContext.CancellationToken);
        reloaded!.Ship("TRACK-001");
        await _repository.SaveAsync(reloaded, TestContext.CancellationToken);

        // Third load: should see both events applied
        var final = await _repository.LoadAsync(orderId, TestContext.CancellationToken);

        Assert.IsNotNull(final);
        Assert.AreEqual("Carol", final.CustomerName);
        Assert.AreEqual("TRACK-001", final.TrackingNumber);
    }

    // ── SaveAsync ─────────────────────────────────────────────────────────────

    [TestMethod]
    public async Task SaveAsync_DoesNothing_WhenNoUncommittedEvents()
    {
        var orderId = Guid.NewGuid();
        var order = new OrderAggregate();
        order.Place(orderId, "Dave", 300m);
        await _repository.SaveAsync(order, TestContext.CancellationToken);

        // No new events raised
        await _repository.SaveAsync(order, TestContext.CancellationToken);

        var records = await _store.GetEventsForAggregateAsync("OrderAggregate", orderId, cancellationToken: TestContext.CancellationToken);
        Assert.HasCount(1, records, "No additional events should have been appended.");
    }

    [TestMethod]
    public async Task SaveAsync_ClearsUncommittedEvents_AfterPersisting()
    {
        var orderId = Guid.NewGuid();
        var order = new OrderAggregate();
        order.Place(orderId, "Eve", 500m);

        await _repository.SaveAsync(order, TestContext.CancellationToken);

        Assert.IsEmpty(order.GetUncommittedEvents());
    }

    [TestMethod]
    public async Task SaveAsync_SetsCorrectVersion_AfterPersisting()
    {
        var orderId = Guid.NewGuid();
        var order = new OrderAggregate();
        order.Place(orderId, "Frank", 25m);
        order.Ship("T99");

        await _repository.SaveAsync(order, TestContext.CancellationToken);

        // Version should equal the number of events replayed via LoadFromHistory, but at
        // the time of saving the aggregate was freshly created (not loaded), so Version = 0.
        // After saving, the DB has 2 events. Reload to verify version is set by LoadFromHistory.
        var loaded = await _repository.LoadAsync(orderId, TestContext.CancellationToken);
        Assert.AreEqual(2L, loaded!.Version);
    }

    // ── Concurrency ───────────────────────────────────────────────────────────

    [TestMethod]
    public async Task SaveAsync_ThrowsOnConcurrencyConflict_WhenSameVersionSavedTwice()
    {
        var orderId = Guid.NewGuid();

        // Two instances both start from the same loaded state (Version = 1 after load).
        var v1 = new OrderAggregate();
        v1.Place(orderId, "Grace", 80m);
        await _repository.SaveAsync(v1, TestContext.CancellationToken);

        var instanceA = await _repository.LoadAsync(orderId, TestContext.CancellationToken);
        var instanceB = await _repository.LoadAsync(orderId, TestContext.CancellationToken);

        instanceA!.Ship("TRACK-A");
        instanceB!.Ship("TRACK-B");

        // First save succeeds
        await _repository.SaveAsync(instanceA, TestContext.CancellationToken);

        // Second save must fail — both have Version = 1 but DB is now at Version = 2
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _repository.SaveAsync(instanceB, TestContext.CancellationToken));
    }

    // ── Snapshot hydration ────────────────────────────────────────────────────

    [TestMethod]
    public async Task LoadAsync_SnapshotOfAnotherAggregateType_IsIgnored()
    {
        var aggregateId = Guid.NewGuid();
        await _store.SaveSnapshotAsync(new Models.Snapshot(
            aggregateId, _tenantService.TenantId, "OtherAggregate", 1, "{}", DateTimeOffset.UtcNow), TestContext.CancellationToken);

        var loaded = await _repository.LoadAsync(aggregateId, TestContext.CancellationToken);

        Assert.IsNull(loaded);
    }

    [TestMethod]
    public async Task LoadAsync_WithSnapshotOnly_ReturnsAggregateAtSnapshotVersion()
    {
        // Arrange: save a snapshot directly (no hot events — simulates a fully archived aggregate).
        var aggregateId = Guid.NewGuid();
        var tenantId = _tenantService.TenantId;

        await _store.SaveSnapshotAsync(new Models.Snapshot(
            aggregateId, tenantId, "OrderAggregate", 5L,
            "{}", DateTimeOffset.UtcNow), TestContext.CancellationToken);

        // Act
        var loaded = await _repository.LoadAsync(aggregateId, TestContext.CancellationToken);

        // Assert: aggregate returned (not null) with version set from snapshot.
        Assert.IsNotNull(loaded);
        Assert.AreEqual(5L, loaded.Version);
    }

    [TestMethod]
    public async Task LoadAsync_WithSnapshotAndDeltaEvents_ReplaysDeltaOnTopOfSnapshot()
    {
        // Arrange: snapshot at version 1 + one additional (delta) event at version 2.
        var aggregateId = Guid.NewGuid();
        var tenantId = _tenantService.TenantId;
        const long snapshotVersion = 1L;

        // Save snapshot at version 1 (simulating archive boundary).
        await _store.SaveSnapshotAsync(new Models.Snapshot(
            aggregateId, tenantId, "OrderAggregate", snapshotVersion,
            "{}", DateTimeOffset.UtcNow), TestContext.CancellationToken);

        // Append a delta event with expectedVersion = snapshotVersion (hot-tier only).
        await _store.AppendEventAsync(
            tenantId, "OrderAggregate", aggregateId, expectedVersion: snapshotVersion,
            new OrderShipped(aggregateId, "TRACK-DELTA"), cancellationToken: TestContext.CancellationToken);

        // Act
        var loaded = await _repository.LoadAsync(aggregateId, TestContext.CancellationToken);

        // Assert: version is snapshot version + 1 delta event.
        Assert.IsNotNull(loaded);
        Assert.AreEqual(snapshotVersion + 1, loaded.Version);
        Assert.AreEqual("TRACK-DELTA", loaded.TrackingNumber);
    }

    public TestContext TestContext { get; set; }
}
