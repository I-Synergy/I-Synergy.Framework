using System.Text.Json.Serialization;

namespace Sample.EventSourcing.Api.Domain;

/// <summary>
/// Source-generated JSON metadata for the order events. The event store serializes through this context, so the
/// sample has no reflection-based JSON on the write path.
/// </summary>
[JsonSerializable(typeof(OrderPlaced))]
[JsonSerializable(typeof(OrderShipped))]
[JsonSerializable(typeof(OrderCancelled))]
[JsonSerializable(typeof(OrderDetailsUpdated))]
public partial class OrderEventJsonContext : JsonSerializerContext
{
}
