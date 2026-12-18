using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.EntityFramework.Options;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles;
using ISynergy.Framework.EventSourcing.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

[TestClass]
[RequiresUnreferencedCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
[RequiresDynamicCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
public class EventStoreTenantGuardTests
{
    private const string Aggregate = "OrderAggregate";

    private TestTenantService _tenantService = null!;
    private EventSourcingDbContext _context = null!;

    [TestInitialize]
    public void Setup()
    {
        _tenantService = new TestTenantService();
        _context = EventSourcingDbContextFactory.Create(_tenantService);
    }

    [TestCleanup]
    public void Cleanup() => _context.Dispose();

    private EventStore CreateStore(TenantGuardModes mode)
    {
        var guard = new EventSourcingTenantGuard(
            _tenantService,
            Microsoft.Extensions.Options.Options.Create(new EventSourcingTenantGuardOptions { Mode = mode }),
            NullLogger<EventSourcingTenantGuard>.Instance);

        return new EventStore(
            _context,
            _tenantService,
            new DictionaryEventTypeResolver(new Dictionary<string, Type>
            {
                [nameof(OrderPlaced)] = typeof(OrderPlaced),
                [nameof(OrderShipped)] = typeof(OrderShipped),
            }),
            new JsonSourceGeneratedEventSerializer(TestEventJsonContext.Default),
            guard);
    }

    private static Models.Snapshot SnapshotFor(Guid tenantId, Guid aggregateId, long version) =>
        new(aggregateId, tenantId, Aggregate, version, "{}", DateTimeOffset.UtcNow);

    // ── Ambient (default) ─────────────────────────────────────────────────────

    [TestMethod]
    public async Task AppendEventAsync_TenantMismatchWithAmbient_ThrowsAndWritesNothing()
    {
        var store = CreateStore(TenantGuardModes.Ambient);
        var otherTenant = Guid.NewGuid();
        var aggregateId = Guid.NewGuid();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            store.AppendEventAsync(otherTenant, Aggregate, aggregateId, 0,
                new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken));

        Assert.IsFalse(await _context.Events.IgnoreQueryFilters().AnyAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task AppendEventAsync_TenantMatchesAmbient_Passes()
    {
        var store = CreateStore(TenantGuardModes.Ambient);
        var aggregateId = Guid.NewGuid();

        var version = await store.AppendEventAsync(_tenantService.TenantId, Aggregate, aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken);

        Assert.AreEqual(1L, version);
    }

    [TestMethod]
    public async Task AppendEventAsync_NoAmbientTenant_IsAllowedInAmbientMode()
    {
        _tenantService.SetTenant(Guid.Empty);
        var store = CreateStore(TenantGuardModes.Ambient);
        var aggregateId = Guid.NewGuid();

        var version = await store.AppendEventAsync(Guid.NewGuid(), Aggregate, aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken);

        Assert.AreEqual(1L, version);
    }

    [TestMethod]
    public async Task AppendEventAsync_NoAmbientTenant_IsRefusedInStrictMode()
    {
        _tenantService.SetTenant(Guid.Empty);
        var store = CreateStore(TenantGuardModes.Strict);
        var aggregateId = Guid.NewGuid();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            store.AppendEventAsync(Guid.NewGuid(), Aggregate, aggregateId, 0,
                new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task AppendEventAsync_NoAmbientTenantInStrictMode_PassesInsideSystemScope()
    {
        _tenantService.SetTenant(Guid.Empty);
        var store = CreateStore(TenantGuardModes.Strict);
        var aggregateId = Guid.NewGuid();

        using (EventSourcingSystemScope.Begin("test: projection without tenant"))
        {
            var version = await store.AppendEventAsync(Guid.NewGuid(), Aggregate, aggregateId, 0,
                new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken);

            Assert.AreEqual(1L, version);
        }
    }

    [TestMethod]
    public async Task SaveSnapshotAsync_TenantMismatchWithAmbient_Throws()
    {
        var store = CreateStore(TenantGuardModes.Ambient);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            store.SaveSnapshotAsync(SnapshotFor(Guid.NewGuid(), Guid.NewGuid(), 3L), TestContext.CancellationToken));

        Assert.IsFalse(await _context.Snapshots.IgnoreQueryFilters().AnyAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task SaveSnapshotAsync_TenantMatchesAmbient_Passes()
    {
        var store = CreateStore(TenantGuardModes.Ambient);
        var aggregateId = Guid.NewGuid();

        await store.SaveSnapshotAsync(SnapshotFor(_tenantService.TenantId, aggregateId, 3L), TestContext.CancellationToken);

        Assert.IsNotNull(await store.GetSnapshotAsync(aggregateId, TestContext.CancellationToken));
    }

    // ── System scope ──────────────────────────────────────────────────────────

    [TestMethod]
    public async Task AppendEventAsync_TenantMismatch_PassesInsideSystemScope()
    {
        var store = CreateStore(TenantGuardModes.Ambient);
        var otherTenant = Guid.NewGuid();
        var aggregateId = Guid.NewGuid();

        using (EventSourcingSystemScope.Begin("test: cross-tenant write"))
        {
            var version = await store.AppendEventAsync(otherTenant, Aggregate, aggregateId, 0,
                new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken);

            Assert.AreEqual(1L, version);
        }
    }

    [TestMethod]
    public async Task AppendEventAsync_TenantMismatch_ThrowsAgainAfterSystemScopeIsDisposed()
    {
        var store = CreateStore(TenantGuardModes.Ambient);
        var otherTenant = Guid.NewGuid();
        var aggregateId = Guid.NewGuid();

        using (EventSourcingSystemScope.Begin("test: scope ends"))
        {
            Assert.IsTrue(EventSourcingSystemScope.IsActive);
        }

        Assert.IsFalse(EventSourcingSystemScope.IsActive);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            store.AppendEventAsync(otherTenant, Aggregate, aggregateId, 0,
                new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken));
    }

    [TestMethod]
    public void SystemScope_NestedScope_RestoresTheOuterScopeOnDispose()
    {
        using var outer = EventSourcingSystemScope.Begin("test: outer");
        using (EventSourcingSystemScope.Begin("test: inner"))
        {
            Assert.IsTrue(EventSourcingSystemScope.IsActive);
        }

        Assert.IsTrue(EventSourcingSystemScope.IsActive);
    }

    [TestMethod]
    public void SystemScope_BlankReason_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => EventSourcingSystemScope.Begin(" "));
    }

    // ── Off ───────────────────────────────────────────────────────────────────

    [TestMethod]
    public async Task AppendEventAsync_TenantMismatch_PassesInOffMode()
    {
        var store = CreateStore(TenantGuardModes.Off);
        var otherTenant = Guid.NewGuid();
        var aggregateId = Guid.NewGuid();

        var version = await store.AppendEventAsync(otherTenant, Aggregate, aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken);

        Assert.AreEqual(1L, version);
    }

    [TestMethod]
    public async Task AppendEventAsync_OffMode_KeepsTheVersionInTheConcurrencyMessage()
    {
        var store = CreateStore(TenantGuardModes.Off);
        var otherTenant = Guid.NewGuid();
        var aggregateId = Guid.NewGuid();
        await store.AppendEventAsync(otherTenant, Aggregate, aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.AppendEventAsync(otherTenant, Aggregate, aggregateId, 0,
                new OrderShipped(aggregateId, "T1"), cancellationToken: TestContext.CancellationToken));

        StringAssert.Contains(ex.Message, "current version is 1");
    }

    // ── Concurrency message ───────────────────────────────────────────────────

    [TestMethod]
    public async Task AppendEventAsync_MatchingTenantConflict_KeepsTheVersionInTheMessage()
    {
        var store = CreateStore(TenantGuardModes.Ambient);
        var aggregateId = Guid.NewGuid();
        await store.AppendEventAsync(_tenantService.TenantId, Aggregate, aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.AppendEventAsync(_tenantService.TenantId, Aggregate, aggregateId, 0,
                new OrderShipped(aggregateId, "T1"), cancellationToken: TestContext.CancellationToken));

        StringAssert.Contains(ex.Message, "current version is 1");
    }

    [TestMethod]
    public async Task AppendEventAsync_ConflictWithoutAmbientTenant_DoesNotRevealTheOtherTenantsVersion()
    {
        var aggregateId = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        using (EventSourcingSystemScope.Begin("test: seed another tenant"))
        {
            var seed = CreateStore(TenantGuardModes.Ambient);
            await seed.AppendEventsAsync(otherTenant, Aggregate, aggregateId, 0,
                [new OrderPlaced(aggregateId, "Alice", 10m), new OrderShipped(aggregateId, "T1")],
                TestContext.CancellationToken);
        }

        _tenantService.SetTenant(Guid.Empty);
        var store = CreateStore(TenantGuardModes.Ambient);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.AppendEventAsync(otherTenant, Aggregate, aggregateId, 0,
                new OrderPlaced(aggregateId, "Bob", 5m), cancellationToken: TestContext.CancellationToken));

        Assert.IsFalse(ex.Message.Contains("current version", StringComparison.Ordinal));
        Assert.IsFalse(ex.Message.Contains("expected version 0", StringComparison.Ordinal));
    }

    public TestContext TestContext { get; set; }
}
