using System.Text.Json.Serialization;

namespace ISynergy.Framework.Core.Serializers;

/// <summary>
/// Source-generated context that opts in to string enums. Used with <see cref="DefaultJsonSerializers.WithContext"/>.
/// </summary>
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(SerializerPayload))]
internal sealed partial class OptedInJsonContext : JsonSerializerContext
{
}
