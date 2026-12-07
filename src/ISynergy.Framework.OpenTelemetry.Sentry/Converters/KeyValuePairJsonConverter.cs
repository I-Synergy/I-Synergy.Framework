using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.OpenTelemetry.Sentry.Converters;

/// <summary>
/// JSON converter factory for <see cref="KeyValuePair{TKey, TValue}"/> types.
/// System.Text.Json cannot serialize KeyValuePair natively because its constructor
/// parameter names are null. This converter handles the serialization as
/// {"Key": ..., "Value": ...}.
/// </summary>
/// <remarks>
/// This is registered globally because Sentry SDK uses its own internal
/// <see cref="JsonSerializerOptions"/> that we cannot customize directly.
/// Registering the converter on <see cref="JsonSerializerOptions.Default"/>
/// before Sentry initializes ensures the converter is available when Sentry
/// serializes device contexts (which may contain KeyValuePair values on iOS).
/// </remarks>
public sealed class KeyValuePairJsonConverterFactory : JsonConverterFactory
{
    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
    {
        if (!typeToConvert.IsGenericType)
            return false;

        return typeToConvert.GetGenericTypeDefinition() == typeof(KeyValuePair<,>);
    }

    /// <inheritdoc />
    /// <remarks>
    /// AOT-safe: MakeGenericType/Activator.CreateInstance can't construct a generic
    /// instantiation that wasn't seen at compile time -- NativeAOT throws NotSupportedException
    /// for any (keyType, valueType) pair not already closed somewhere in the compiled app.
    /// Dispatches statically to the combinations Sentry is actually known to need instead.
    /// KeyValuePair&lt;string, bool&gt; is the confirmed case (iOS device context); string/object
    /// and string/string are included defensively for other tags/extra-data shapes Sentry may
    /// serialize. Add a case here (not back a MakeGenericType call) if another combination
    /// turns up.
    /// </remarks>
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var keyType = typeToConvert.GetGenericArguments()[0];
        var valueType = typeToConvert.GetGenericArguments()[1];

        if (keyType == typeof(string) && valueType == typeof(bool))
            return new KeyValuePairJsonConverter<string, bool>();
        if (keyType == typeof(string) && valueType == typeof(string))
            return new KeyValuePairJsonConverter<string, string>();
        if (keyType == typeof(string) && valueType == typeof(object))
            return new KeyValuePairJsonConverter<string, object>();

        throw new NotSupportedException(
            $"KeyValuePairJsonConverterFactory has no statically-registered converter for " +
            $"KeyValuePair<{keyType.Name}, {valueType.Name}>. MakeGenericType/Activator.CreateInstance " +
            "aren't NativeAOT-safe, so this must be added as an explicit case instead of resolved dynamically.");
    }
}

/// <summary>
/// JSON converter for a specific <see cref="KeyValuePair{TKey, TValue}"/> type.
/// </summary>
/// <remarks>
/// Reflection-free: <see cref="string"/>, <see cref="bool"/>, numbers, dates, <see cref="Guid"/> and <see cref="object"/>
/// values are read and written directly. Any other value goes through
/// <see cref="JsonSerializerOptions.GetTypeInfo(Type)"/>, which resolves metadata from the options' own resolver (the
/// reflection resolver on the JIT, a source-generated context when trimming or publishing with Native AOT) and throws
/// <see cref="NotSupportedException"/> if the resolver does not know the type.
/// </remarks>
public sealed class KeyValuePairJsonConverter<TKey, TValue> : JsonConverter<KeyValuePair<TKey, TValue>>
{
    /// <inheritdoc />
    public override KeyValuePair<TKey, TValue> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // This converter is only needed for serialization (Sentry writes, not reads).
        // Reading is unlikely to be called but we implement it for completeness.
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Expected start of object");

        TKey key = default!;
        TValue value = default!;
        bool keySet = false;
        bool valueSet = false;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                break;

            if (reader.TokenType != JsonTokenType.PropertyName)
                continue;

            var propertyName = reader.GetString();
            reader.Read();

            switch (propertyName)
            {
                case "Key":
                    key = ReadValue<TKey>(ref reader, options)!;
                    keySet = true;
                    break;
                case "Value":
                    value = ReadValue<TValue>(ref reader, options)!;
                    valueSet = true;
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        if (!keySet || !valueSet)
            throw new JsonException("KeyValuePair JSON must contain both Key and Value properties");

        return new KeyValuePair<TKey, TValue>(key, value);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, KeyValuePair<TKey, TValue> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("Key");
        WriteValue(writer, value.Key, options);
        writer.WritePropertyName("Value");
        WriteValue(writer, value.Value, options);
        writer.WriteEndObject();
    }

    private static T? ReadValue<T>(ref Utf8JsonReader reader, JsonSerializerOptions options)
    {
        if (typeof(T) == typeof(string))
            return (T?)(object?)reader.GetString();

        if (typeof(T) == typeof(bool))
            return (T)(object)reader.GetBoolean();

        if (typeof(T) == typeof(object))
        {
            if (reader.TokenType == JsonTokenType.Null)
                return default;

            // Same shape the object converter produces: a detached JsonElement.
            using var document = JsonDocument.ParseValue(ref reader);
            return (T)(object)document.RootElement.Clone();
        }

#if NET11_0_OR_GREATER
        return JsonSerializer.Deserialize(ref reader, options.GetTypeInfo<T>());
#else
        // The generic GetTypeInfo<T>() is not available before .NET 11.
        return JsonSerializer.Deserialize(ref reader, (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T)));
#endif
    }

    private static void WriteValue<T>(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case null: writer.WriteNullValue(); return;
            case string text: writer.WriteStringValue(text); return;
            case bool flag: writer.WriteBooleanValue(flag); return;
            case int number: writer.WriteNumberValue(number); return;
            case long number: writer.WriteNumberValue(number); return;
            case double number: writer.WriteNumberValue(number); return;
            case float number: writer.WriteNumberValue(number); return;
            case decimal number: writer.WriteNumberValue(number); return;
            case short number: writer.WriteNumberValue(number); return;
            case byte number: writer.WriteNumberValue(number); return;
            case sbyte number: writer.WriteNumberValue(number); return;
            case uint number: writer.WriteNumberValue(number); return;
            case ulong number: writer.WriteNumberValue(number); return;
            case ushort number: writer.WriteNumberValue(number); return;
            case DateTime date: writer.WriteStringValue(date); return;
            case DateTimeOffset date: writer.WriteStringValue(date); return;
            case Guid guid: writer.WriteStringValue(guid); return;
            case JsonElement element: element.WriteTo(writer); return;
        }

        // Serialize by the runtime type, as the object converter does, using the options' own resolver.
        JsonSerializer.Serialize(writer, value, options.GetTypeInfo(value.GetType()));
    }
}
