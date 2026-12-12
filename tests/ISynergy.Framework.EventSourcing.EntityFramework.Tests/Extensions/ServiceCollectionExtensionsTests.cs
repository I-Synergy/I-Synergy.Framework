using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.EventSourcing.Abstractions.Aggregates;
using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using ISynergy.Framework.EventSourcing.EntityFramework.Extensions;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles;
using ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles.ScanA;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Extensions;

/// <summary>
/// Tests the registration of the Entity Framework event store. The store runs on the EF Core in-memory provider.
/// </summary>
[TestClass]
[RequiresUnreferencedCode("These tests register the Entity Framework event store, which is reflection based and requires dynamic code.")]
[RequiresDynamicCode("These tests register the Entity Framework event store, which is reflection based and requires dynamic code.")]
public class ServiceCollectionExtensionsTests
{
    private static readonly System.Reflection.Assembly TestAssembly = typeof(OrderPlaced).Assembly;
    private static readonly string[] ExpectedGlobalNamespaceNames = ["GlobalNamespaceScanEvent"];

    private static ServiceCollection CreateServices(TestTenantService? tenantService = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ITenantService>(tenantService ?? new TestTenantService());
        return services;
    }

    private static void UseInMemory(DbContextOptionsBuilder builder) =>
        builder.UseInMemoryDatabase(Guid.NewGuid().ToString());

    private static ServiceProvider BuildScanned(ServiceCollection services)
    {
        services.AddEventSourcingEntityFramework(UseInMemory, TestEventJsonContext.Default, TestAssembly);
        return services.BuildServiceProvider(validateScopes: true);
    }

    // ------------------------------------------------------------------ //
    // Assembly scan overload
    // ------------------------------------------------------------------ //

    [TestMethod]
    public void AddEventSourcingEntityFramework_NoAssemblies_ThrowsArgumentException()
    {
        var services = CreateServices();

        var exception = Assert.ThrowsExactly<ArgumentException>(
            () => services.AddEventSourcingEntityFramework(UseInMemory, TestEventJsonContext.Default));

        Assert.AreEqual("eventAssemblies", exception.ParamName);
    }

    [TestMethod]
    public void AddEventSourcingEntityFramework_NullAssemblies_ThrowsArgumentNullException()
    {
        var services = CreateServices();

        Assert.ThrowsExactly<ArgumentNullException>(
            () => services.AddEventSourcingEntityFramework(UseInMemory, TestEventJsonContext.Default, (System.Reflection.Assembly[])null!));
    }

    [TestMethod]
    public void AddEventSourcingEntityFramework_AssemblyScan_ReturnsSameServiceCollection()
    {
        var services = CreateServices();

        var result = services.AddEventSourcingEntityFramework(UseInMemory, TestEventJsonContext.Default, TestAssembly);

        Assert.AreSame(services, result);
    }

    [TestMethod]
    public void AddEventSourcingEntityFramework_AssemblyScan_ResolvesEventsByFullNameAndUniqueShortName()
    {
        using var provider = BuildScanned(CreateServices());
        var resolver = provider.GetRequiredService<IEventTypeResolver>();

        Assert.AreEqual(typeof(OrderPlaced), resolver.Resolve(typeof(OrderPlaced).FullName!));
        Assert.AreEqual(typeof(OrderPlaced), resolver.Resolve(nameof(OrderPlaced)));
        Assert.AreEqual(typeof(OrderShipped), resolver.Resolve(nameof(OrderShipped)));
    }

    [TestMethod]
    public void AddEventSourcingEntityFramework_AssemblyScan_WritesTheFullName()
    {
        using var provider = BuildScanned(CreateServices());
        var resolver = provider.GetRequiredService<IEventTypeResolver>();

        var name = resolver.GetTypeName(typeof(OrderPlaced));
        var names = resolver.GetTypeNames(typeof(OrderPlaced));

        Assert.AreEqual(typeof(OrderPlaced).FullName, name);
        Assert.AreEqual(name, names[0]);
        Assert.Contains(nameof(OrderPlaced), names);
    }

    [TestMethod]
    public void AddEventSourcingEntityFramework_AssemblyScan_IgnoresTypesThatAreNotDomainEvents()
    {
        using var provider = BuildScanned(CreateServices());
        var resolver = provider.GetRequiredService<IEventTypeResolver>();

        Assert.IsNull(resolver.Resolve(typeof(TestTenantService).FullName!));
        Assert.IsNull(resolver.Resolve(nameof(TestTenantService)));
    }

    [TestMethod]
    public void AddEventSourcingEntityFramework_AmbiguousShortName_OmitsTheShortNameButKeepsFullNames()
    {
        using var provider = BuildScanned(CreateServices());
        var resolver = provider.GetRequiredService<IEventTypeResolver>();

        Assert.IsNull(resolver.Resolve(nameof(SharedShortNameEvent)));
        Assert.AreEqual(typeof(SharedShortNameEvent), resolver.Resolve(typeof(SharedShortNameEvent).FullName!));
        Assert.AreEqual(
            typeof(TestDoubles.ScanB.SharedShortNameEvent),
            resolver.Resolve(typeof(TestDoubles.ScanB.SharedShortNameEvent).FullName!));
    }

    [TestMethod]
    public void AddEventSourcingEntityFramework_GlobalNamespaceEvent_IsRegisteredOnceUnderItsOnlyName()
    {
        using var provider = BuildScanned(CreateServices());
        var resolver = provider.GetRequiredService<IEventTypeResolver>();

        var names = resolver.GetTypeNames(typeof(GlobalNamespaceScanEvent));

        Assert.AreEqual(typeof(GlobalNamespaceScanEvent), resolver.Resolve("GlobalNamespaceScanEvent"));
        Assert.AreSequenceEqual(ExpectedGlobalNamespaceNames, names);
    }

    // ------------------------------------------------------------------ //
    // Explicit type map overload
    // ------------------------------------------------------------------ //

    [TestMethod]
    public void AddEventSourcingEntityFramework_NullTypeMap_ThrowsArgumentNullException()
    {
        var services = CreateServices();

        Assert.ThrowsExactly<ArgumentNullException>(
            () => services.AddEventSourcingEntityFramework(UseInMemory, TestEventJsonContext.Default, (IReadOnlyDictionary<string, Type>)null!));
    }

    [TestMethod]
    public void AddEventSourcingEntityFramework_TypeMap_UsesTheGivenNamesOnly()
    {
        var services = CreateServices();
        var result = services.AddEventSourcingEntityFramework(
            UseInMemory,
            TestEventJsonContext.Default,
            new Dictionary<string, Type> { ["order.placed"] = typeof(OrderPlaced) });
        using var provider = services.BuildServiceProvider(validateScopes: true);
        var resolver = provider.GetRequiredService<IEventTypeResolver>();

        Assert.AreSame(services, result);
        Assert.AreEqual(typeof(OrderPlaced), resolver.Resolve("order.placed"));
        Assert.AreEqual("order.placed", resolver.GetTypeName(typeof(OrderPlaced)));
        Assert.IsNull(resolver.Resolve(nameof(OrderPlaced)));
    }

    // ------------------------------------------------------------------ //
    // Registered services
    // ------------------------------------------------------------------ //

    [TestMethod]
    public void AddEventSourcingEntityFramework_Always_RegistersTheStoreScopedAndTheResolverAndSerializerAsSingletons()
    {
        var services = CreateServices();
        services.AddEventSourcingEntityFramework(UseInMemory, TestEventJsonContext.Default, TestAssembly);
        using var provider = services.BuildServiceProvider(validateScopes: true);

        using var scope = provider.CreateScope();
        var firstStore = scope.ServiceProvider.GetRequiredService<IEventStore>();
        var sameScopeStore = scope.ServiceProvider.GetRequiredService<IEventStore>();
        using var otherScope = provider.CreateScope();
        var otherStore = otherScope.ServiceProvider.GetRequiredService<IEventStore>();

        Assert.IsInstanceOfType<EventStore>(firstStore);
        Assert.AreSame(firstStore, sameScopeStore);
        Assert.AreNotSame(firstStore, otherStore);
        Assert.AreSame(provider.GetRequiredService<IEventTypeResolver>(), provider.GetRequiredService<IEventTypeResolver>());
        Assert.IsInstanceOfType<JsonSourceGeneratedEventSerializer>(provider.GetRequiredService<IEventSerializer>());
    }

    [TestMethod]
    public async Task AddEventSourcingEntityFramework_ResolvedStore_PersistsEventsUnderTheScannedName()
    {
        var tenantService = new TestTenantService();
        using var provider = BuildScanned(CreateServices(tenantService));
        using var scope = provider.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IEventStore>();
        var aggregateId = Guid.NewGuid();

        var version = await store.AppendEventAsync(
            tenantService.TenantId, "OrderAggregate", aggregateId, 0,
            new OrderPlaced(aggregateId, "Alice", 25m), cancellationToken: TestContext.CancellationToken);
        var records = await store.GetEventsByTypeAsync<OrderPlaced>(cancellationToken: TestContext.CancellationToken);

        Assert.AreEqual(1L, version);
        Assert.HasCount(1, records);
        Assert.AreEqual(typeof(OrderPlaced).FullName, records[0].EventType);
    }

    // ------------------------------------------------------------------ //
    // AddAggregateRepository
    // ------------------------------------------------------------------ //

    [TestMethod]
    public void AddAggregateRepository_Always_RegistersTheRepositoryAsScoped()
    {
        var services = new ServiceCollection();

        var result = services.AddAggregateRepository<OrderAggregate, Guid>();

        var descriptor = services.Single(d => d.ServiceType == typeof(IAggregateRepository<OrderAggregate, Guid>));
        Assert.AreSame(services, result);
        Assert.AreEqual(ServiceLifetime.Scoped, descriptor.Lifetime);
        Assert.AreEqual(typeof(AggregateRepository<OrderAggregate, Guid>), descriptor.ImplementationType);
    }

    [TestMethod]
    public async Task AddAggregateRepository_WithTheEventStore_SavesAndReloadsAnAggregate()
    {
        var services = CreateServices();
        services.AddAggregateRepository<OrderAggregate, Guid>();
        using var provider = BuildScanned(services);
        using var scope = provider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAggregateRepository<OrderAggregate, Guid>>();
        var orderId = Guid.NewGuid();
        var order = new OrderAggregate();
        order.Place(orderId, "Alice", 150m);

        await repository.SaveAsync(order, TestContext.CancellationToken);
        var loaded = await repository.LoadAsync(orderId, TestContext.CancellationToken);

        Assert.IsNotNull(loaded);
        Assert.AreEqual("Alice", loaded.CustomerName);
        Assert.AreEqual(150m, loaded.Total);
    }

    public TestContext TestContext { get; set; }
}
