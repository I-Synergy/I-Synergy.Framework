using System.Text.Json.Serialization;

namespace ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles;

/// <summary>JSON metadata for the test events with the default (PascalCase) naming.</summary>
[JsonSerializable(typeof(OrderPlaced))]
[JsonSerializable(typeof(OrderShipped))]
[JsonSerializable(typeof(OrderCancelled))]
internal sealed partial class TestEventJsonContext : JsonSerializerContext
{
}
