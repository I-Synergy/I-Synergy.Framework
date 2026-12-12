using System.Text.Json.Serialization;

namespace ISynergy.Framework.Core.Serializers;

/// <summary>
/// Source-generated context without the string enum opt-in. Enums are written as numbers through it.
/// </summary>
[JsonSerializable(typeof(SerializerPayload))]
internal sealed partial class NotOptedInJsonContext : JsonSerializerContext
{
}
