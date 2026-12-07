using System.Text.Json.Serialization;

namespace ISynergy.Framework.Skills.MessageBus.Examples;

#region message-bus.json-context
/// <summary>Source-generated JSON metadata for the queue messages.</summary>
[JsonSerializable(typeof(OrderPlacedMessage))]
public sealed partial class OrderMessageJsonContext : JsonSerializerContext
{
}
#endregion
