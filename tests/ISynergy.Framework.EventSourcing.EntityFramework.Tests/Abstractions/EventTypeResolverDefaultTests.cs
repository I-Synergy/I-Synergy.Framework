using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;

[TestClass]
public class EventTypeResolverDefaultTests
{
    private static readonly string[] ExpectedWriteName = ["placed"];

    /// <summary>Implements only the required members, so <see cref="IEventTypeResolver.GetTypeNames"/> is the interface default.</summary>
    private sealed class SingleNameResolver : IEventTypeResolver
    {
        public Type? Resolve(string eventTypeName) =>
            eventTypeName == "placed" ? typeof(OrderPlaced) : null;

        public string GetTypeName(Type eventType) => "placed";
    }

    [TestMethod]
    public void GetTypeNames_ResolverWithoutOverride_ReturnsOnlyTheWriteName()
    {
        IEventTypeResolver resolver = new SingleNameResolver();

        var names = resolver.GetTypeNames(typeof(OrderPlaced));

        Assert.AreSequenceEqual(ExpectedWriteName, names);
    }

    [TestMethod]
    [RequiresUnreferencedCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
    [RequiresDynamicCode("EF Core's DbContext constructor is not trim compatible and requires dynamic code.")]
    public async Task GetEventsByTypeAsync_ResolverWithoutOverride_MatchesRowsStoredUnderTheWriteName()
    {
        var tenantService = new TestTenantService();
        using var context = EventSourcingDbContextFactory.Create(tenantService);
        var resolver = new SingleNameResolver();
        var store = new EventStore(context, tenantService, resolver, new JsonSourceGeneratedEventSerializer(TestEventJsonContext.Default));
        var aggregateId = Guid.NewGuid();
        await store.AppendEventAsync(tenantService.TenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 10m), cancellationToken: TestContext.CancellationToken);

        var records = await store.GetEventsByTypeAsync<OrderPlaced>(cancellationToken: TestContext.CancellationToken);

        Assert.HasCount(1, records);
        Assert.AreEqual("placed", records[0].EventType);
    }

    public TestContext TestContext { get; set; }
}
