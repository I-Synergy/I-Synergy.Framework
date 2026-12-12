using ISynergy.Framework.EventSourcing.Models;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.EventSourcing.Storage.Azure.Serialization;

/// <summary>
/// Source-generated JSON metadata for the event archive blobs, so archives are read and written without reflection.
/// Output is identical to the previous reflection-based options (camelCase property names, compact).
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = false)]
[JsonSerializable(typeof(IReadOnlyList<EventRecord>))]
[JsonSerializable(typeof(List<EventRecord>))]
internal sealed partial class EventArchiveJsonContext : JsonSerializerContext
{
}
