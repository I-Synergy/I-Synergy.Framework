using System.Text.Json.Serialization;

namespace ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles;

/// <summary>JSON metadata for the test events that declares camelCase naming, used to prove stored PascalCase payloads still read.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(OrderPlaced))]
[JsonSerializable(typeof(OrderShipped))]
[JsonSerializable(typeof(OrderCancelled))]
internal sealed partial class CamelCaseTestEventJsonContext : JsonSerializerContext
{
}
