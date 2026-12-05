using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

/// <summary>
/// Trim- and Native AOT-safe implementation of <see cref="IEventSerializer"/> that serializes events with
/// source-generated type metadata supplied by the consumer.
/// </summary>
/// <remarks>
/// <para>
/// The serializer owns its <see cref="JsonSerializerOptions"/>: property names are PascalCase with no naming policy
/// (the shape the reflection path wrote before it was removed), reads are case-insensitive, and payloads are not
/// indented. Every concrete event type must be declared with <c>[JsonSerializable(typeof(...))]</c> on the metadata
/// source, for example a <see cref="JsonSerializerContext"/>:
/// </para>
/// <code>
/// [JsonSerializable(typeof(OrderPlaced))]
/// [JsonSerializable(typeof(OrderShipped))]
/// public partial class OrderEventJsonContext : JsonSerializerContext { }
/// </code>
/// </remarks>
public sealed class JsonSourceGeneratedEventSerializer : IEventSerializer
{
    private readonly JsonSerializerOptions _options;

    /// <summary>
    /// Initializes a new instance of <see cref="JsonSourceGeneratedEventSerializer"/>.
    /// </summary>
    /// <param name="typeInfoResolver">
    /// Source-generated type metadata that declares every event type. A <see cref="JsonSerializerContext"/> is one.
    /// </param>
    public JsonSourceGeneratedEventSerializer(IJsonTypeInfoResolver typeInfoResolver)
    {
        ArgumentNullException.ThrowIfNull(typeInfoResolver);

        _options = new JsonSerializerOptions
        {
            TypeInfoResolver = typeInfoResolver,
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = null,
            WriteIndented = false,
        };
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// Thrown when the concrete event type is not declared on the type metadata.
    /// </exception>
    public string Serialize(IDomainEvent @event)
    {
        var typeInfo = GetTypeInfo(@event.GetType());
        return JsonSerializer.Serialize(@event, typeInfo);
    }

    /// <inheritdoc />
    public IDomainEvent? Deserialize(string data, Type type)
    {
        var typeInfo = _options.GetTypeInfo(type);
        return typeInfo is null ? null : JsonSerializer.Deserialize(data, typeInfo) as IDomainEvent;
    }

    private JsonTypeInfo GetTypeInfo(Type eventType) =>
        _options.GetTypeInfo(eventType)
        ?? throw new InvalidOperationException(
            $"Type '{eventType.FullName}' is not declared on the JSON type metadata supplied to the serializer. " +
            "Add [JsonSerializable(typeof(YourEventType))] to the metadata source.");
}
