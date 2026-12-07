using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.Models;
using ISynergy.Framework.EventSourcing.Storage.Azure.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace ISynergy.Framework.EventSourcing.Storage.Azure.Tests.Services;

[TestClass]
public class EventArchiveJsonContextTest
{
    // The exact options the archive used before it moved to source generation. Archives already written with
    // them must stay readable, and new archives must stay byte-identical.
    private static readonly JsonSerializerOptions Legacy = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private static readonly IReadOnlyList<EventRecord> Events =
    [
        new(Guid.Parse("11111111-1111-1111-1111-111111111111"), Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "Order", Guid.Parse("33333333-3333-3333-3333-333333333333"), 3, "OrderPlaced", "{\"a\":1}", "{\"m\":true}",
            new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), "user-1", EventRecordTypes.DomainEvent),
        new(Guid.Empty, Guid.Empty, "Order", Guid.Empty, 4, "OrderShipped", "{}", null,
            new DateTimeOffset(2026, 1, 2, 3, 4, 6, TimeSpan.Zero), null)
    ];

    [TestMethod]
    [RequiresUnreferencedCode("The test compares the source-generated output with the legacy reflection-based System.Text.Json output.")]
    [RequiresDynamicCode("The test compares the source-generated output with the legacy reflection-based System.Text.Json output.")]
    public void Serialize_MatchesLegacyReflectionOutput()
    {
        var generated = JsonSerializer.Serialize(Events, EventArchiveJsonContext.Default.IReadOnlyListEventRecord);
        var legacy = JsonSerializer.Serialize(Events, Legacy);

        Assert.AreEqual(legacy, generated);
    }

    [TestMethod]
    [RequiresUnreferencedCode("The test compares the source-generated output with the legacy reflection-based System.Text.Json output.")]
    [RequiresDynamicCode("The test compares the source-generated output with the legacy reflection-based System.Text.Json output.")]
    public void Deserialize_ReadsLegacyOutput_RoundTrip()
    {
        var legacyJson = JsonSerializer.Serialize(Events, Legacy);

        var read = JsonSerializer.Deserialize(legacyJson, EventArchiveJsonContext.Default.ListEventRecord);

        Assert.IsNotNull(read);
        Assert.AreSequenceEqual(Events.ToList(), read);
    }
}
