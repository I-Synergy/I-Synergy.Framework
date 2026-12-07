using System.Text.Json.Serialization;

namespace ISynergy.Framework.Skills.EventSourcing.Examples;

#region event-sourcing.json-context
/// <summary>Source-generated JSON metadata for the events and the snapshot state of Order.</summary>
[JsonSerializable(typeof(OrderPlaced))]
[JsonSerializable(typeof(decimal))]
public sealed partial class OrderJsonContext : JsonSerializerContext
{
}
#endregion
