using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using ISynergy.Framework.EventSourcing.EntityFramework.Extensions;
using ISynergy.Framework.EventSourcing.EntityFramework.Services;
using ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

/// <summary>
/// Golden compatibility tests for payloads and names written by the reflection path that was removed.
/// The literal payload has the shape the reflection serializer wrote: PascalCase property names, no indentation,
/// <c>DateTimeOffset</c> in ISO 8601 form. The stored name is the CLR full name. The literal was checked against the
/// reflection serializer before that serializer was removed.
/// </summary>
[TestClass]
[RequiresUnreferencedCode("These tests register the Entity Framework event store, which is reflection based and requires dynamic code.")]
[RequiresDynamicCode("These tests register the Entity Framework event store, which is reflection based and requires dynamic code.")]
public class EventCompatibilityGoldenTests
{
    /// <summary>A stored <c>OrderPlaced</c> payload as the reflection path wrote it.</summary>
    private const string OrderPlacedPayload =
        "{\"EventId\":\"6f1c1d1e-0000-4000-8000-000000000001\"," +
        "\"OccurredAt\":\"2026-01-02T03:04:05+00:00\"," +
        "\"OrderId\":\"6f1c1d1e-0000-4000-8000-000000000002\"," +
        "\"CustomerName\":\"Alice\"," +
        "\"Total\":99.99}";

    private static readonly string[] OrderPlacedPropertyNames =
        ["EventId", "OccurredAt", "OrderId", "CustomerName", "Total"];

    [TestMethod]
    public void Serialize_OrderPlaced_WritesPascalCaseUnindentedPayload()
    {
        var serializer = new JsonSourceGeneratedEventSerializer(TestEventJsonContext.Default);
        var json = serializer.Serialize(new OrderPlaced(Guid.NewGuid(), "Alice", 99.99m));

        Assert.IsFalse(json.Contains('\n'), "payload must not be indented");
        using var document = JsonDocument.Parse(json);
        var names = document.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.AreSequenceEqual(OrderPlacedPropertyNames, names, SequenceOrder.InAnyOrder);
    }

    [TestMethod]
    public void Serialize_OrderPlaced_ThroughCamelCaseContext_StillWritesPascalCase()
    {
        var serializer = new JsonSourceGeneratedEventSerializer(CamelCaseTestEventJsonContext.Default);
        var json = serializer.Serialize(new OrderPlaced(Guid.NewGuid(), "Alice", 99.99m));

        using var document = JsonDocument.Parse(json);
        var names = document.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.AreSequenceEqual(OrderPlacedPropertyNames, names, SequenceOrder.InAnyOrder);
    }

    [TestMethod]
    public void Deserialize_StoredOrderPlacedPayload_ReturnsEvent()
    {
        var serializer = new JsonSourceGeneratedEventSerializer(TestEventJsonContext.Default);

        var @event = serializer.Deserialize(OrderPlacedPayload, typeof(OrderPlaced)) as OrderPlaced;

        AssertOrderPlaced(@event);
    }

    [TestMethod]
    public void Deserialize_StoredOrderPlacedPayload_ThroughCamelCaseContext_ReturnsEvent()
    {
        var serializer = new JsonSourceGeneratedEventSerializer(CamelCaseTestEventJsonContext.Default);

        var @event = serializer.Deserialize(OrderPlacedPayload, typeof(OrderPlaced)) as OrderPlaced;

        AssertOrderPlaced(@event);
    }

    [TestMethod]
    public void Scan_OrderPlaced_WritesFullName()
    {
        var resolver = BuildScannedResolver();

        Assert.AreEqual(typeof(OrderPlaced).FullName, resolver.GetTypeName(typeof(OrderPlaced)));
    }

    [TestMethod]
    public void Scan_StoredFullName_ResolvesOrderPlaced()
    {
        var resolver = BuildScannedResolver();

        Assert.AreEqual(typeof(OrderPlaced), resolver.Resolve(typeof(OrderPlaced).FullName!));
    }

    [TestMethod]
    public void Scan_UnambiguousShortName_ResolvesOrderPlaced()
    {
        var resolver = BuildScannedResolver();

        Assert.AreEqual(typeof(OrderPlaced), resolver.Resolve(nameof(OrderPlaced)));
    }

    private static void AssertOrderPlaced(OrderPlaced? @event)
    {
        Assert.IsNotNull(@event);
        Assert.AreEqual(Guid.Parse("6f1c1d1e-0000-4000-8000-000000000002"), @event.OrderId);
        Assert.AreEqual("Alice", @event.CustomerName);
        Assert.AreEqual(99.99m, @event.Total);
    }

    private static IEventTypeResolver BuildScannedResolver()
    {
        var services = new ServiceCollection();
        services.AddEventSourcingEntityFramework(
            o => o.UseInMemoryDatabase("golden"),
            TestEventJsonContext.Default,
            typeof(OrderPlaced).Assembly);

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IEventTypeResolver>();
    }
}
