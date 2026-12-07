using ISynergy.Framework.OpenTelemetry.Sentry.Converters;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace ISynergy.Framework.OpenTelemetry.Exporters.Tests;

[TestClass]
[RequiresUnreferencedCode("These tests exercise the reflection-based System.Text.Json converter and serializer paths.")]
[RequiresDynamicCode("These tests exercise the reflection-based System.Text.Json converter and serializer paths.")]
public class KeyValuePairJsonConverterTests
{
    private sealed record Payload(string Name, int Count);

    private static readonly JsonSerializerOptions StringIntOptions = CreateStringIntOptions();

    private static JsonSerializerOptions CreateStringIntOptions()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new KeyValuePairJsonConverter<string, int>());
        return options;
    }

    private static JsonSerializerOptions Options()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new KeyValuePairJsonConverterFactory());
        return options;
    }

    [TestMethod]
    public void StringBool_WritesKeyAndValueObject()
    {
        var json = JsonSerializer.Serialize(new KeyValuePair<string, bool>("simulator", true), Options());

        Assert.AreEqual("""{"Key":"simulator","Value":true}""", json);
    }

    [TestMethod]
    public void StringString_RoundTrips()
    {
        var options = Options();
        var json = JsonSerializer.Serialize(new KeyValuePair<string, string>("k", "v"), options);

        var read = JsonSerializer.Deserialize<KeyValuePair<string, string>>(json, options);

        Assert.AreEqual("""{"Key":"k","Value":"v"}""", json);
        Assert.AreEqual(new KeyValuePair<string, string>("k", "v"), read);
    }

    [TestMethod]
    public void StringObject_WritesPrimitivesByRuntimeType()
    {
        var options = Options();

        Assert.AreEqual("""{"Key":"a","Value":42}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", 42), options));
        Assert.AreEqual("""{"Key":"a","Value":1.5}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", 1.5), options));
        Assert.AreEqual("""{"Key":"a","Value":false}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", false), options));
        Assert.AreEqual("""{"Key":"a","Value":"text"}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", "text"), options));
        Assert.AreEqual("""{"Key":"a","Value":null}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", null!), options));
        Assert.AreEqual(
            """{"Key":"a","Value":"11111111-1111-1111-1111-111111111111"}""",
            JsonSerializer.Serialize(new KeyValuePair<string, object>("a", Guid.Parse("11111111-1111-1111-1111-111111111111")), options));
    }

    [TestMethod]
    public void StringObject_ComplexValue_UsesTheOptionsResolver()
    {
        // Reflection resolver is available on the JIT, so a record serializes exactly as it did before.
        var json = JsonSerializer.Serialize(new KeyValuePair<string, object>("a", new Payload("n", 2)), Options());

        Assert.AreEqual("""{"Key":"a","Value":{"Name":"n","Count":2}}""", json);
    }

    [TestMethod]
    public void StringObject_Read_ReturnsDetachedJsonElement()
    {
        var options = Options();

        var read = JsonSerializer.Deserialize<KeyValuePair<string, object>>("""{"Key":"a","Value":{"x":1}}""", options);

        Assert.IsInstanceOfType<JsonElement>(read.Value);
        Assert.AreEqual(1, ((JsonElement)read.Value).GetProperty("x").GetInt32());
    }

    [TestMethod]
    public void StringObject_Read_NullValue_IsNull()
    {
        var read = JsonSerializer.Deserialize<KeyValuePair<string, object>>("""{"Key":"a","Value":null}""", Options());

        Assert.IsNull(read.Value);
    }

    [TestMethod]
    public void MissingValue_Throws()
    {
        Assert.ThrowsExactly<JsonException>(
            () => JsonSerializer.Deserialize<KeyValuePair<string, bool>>("""{"Key":"a"}""", Options()));
    }

    [TestMethod]
    public void StringBool_Read_ReturnsBooleanValue()
    {
        var read = JsonSerializer.Deserialize<KeyValuePair<string, bool>>("""{"Key":"simulator","Value":true}""", Options());

        Assert.AreEqual(new KeyValuePair<string, bool>("simulator", true), read);
    }

    [TestMethod]
    public void StringObject_WritesEveryNumericTypeAsJsonNumber()
    {
        var options = Options();

        Assert.AreEqual("""{"Key":"a","Value":9000000000}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", 9000000000L), options));
        Assert.AreEqual("""{"Key":"a","Value":2.5}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", 2.5f), options));
        Assert.AreEqual("""{"Key":"a","Value":12.75}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", 12.75m), options));
        Assert.AreEqual("""{"Key":"a","Value":-3}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", (short)-3), options));
        Assert.AreEqual("""{"Key":"a","Value":200}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", (byte)200), options));
        Assert.AreEqual("""{"Key":"a","Value":-100}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", (sbyte)-100), options));
        Assert.AreEqual("""{"Key":"a","Value":4000000000}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", 4000000000u), options));
        Assert.AreEqual("""{"Key":"a","Value":18000000000000000000}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", 18000000000000000000ul), options));
        Assert.AreEqual("""{"Key":"a","Value":65000}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", (ushort)65000), options));
    }

    [TestMethod]
    public void StringObject_WritesDatesAsIso8601Strings()
    {
        var options = Options();
        var date = new DateTime(2026, 12, 6, 10, 30, 0, DateTimeKind.Utc);
        var offset = new DateTimeOffset(2026, 12, 6, 10, 30, 0, TimeSpan.FromHours(1));

        Assert.AreEqual("""{"Key":"a","Value":"2026-12-06T10:30:00Z"}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", date), options));
        Assert.AreEqual("""{"Key":"a","Value":"2026-12-06T10:30:00+01:00"}""", JsonSerializer.Serialize(new KeyValuePair<string, object>("a", offset), options));
    }

    [TestMethod]
    public void StringObject_JsonElementValue_IsWrittenVerbatim()
    {
        using var document = JsonDocument.Parse("""{"x":[1,2]}""");

        var json = JsonSerializer.Serialize(new KeyValuePair<string, object>("a", document.RootElement.Clone()), Options());

        Assert.AreEqual("""{"Key":"a","Value":{"x":[1,2]}}""", json);
    }

    [TestMethod]
    public void Read_ValueTypeWithoutDirectSupport_UsesTheOptionsTypeInfo()
    {
        var read = JsonSerializer.Deserialize<KeyValuePair<string, int>>("""{"Key":"count","Value":7}""", StringIntOptions);

        Assert.AreEqual(new KeyValuePair<string, int>("count", 7), read);
    }

    [TestMethod]
    public void Write_ValueTypeWithoutDirectSupport_RoundTripsThroughTheOptionsTypeInfo()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new KeyValuePairJsonConverter<string, Payload>());
        var original = new KeyValuePair<string, Payload>("p", new Payload("n", 2));

        var json = JsonSerializer.Serialize(original, options);
        var read = JsonSerializer.Deserialize<KeyValuePair<string, Payload>>(json, options);

        Assert.AreEqual("""{"Key":"p","Value":{"Name":"n","Count":2}}""", json);
        Assert.AreEqual(original, read);
    }

    [TestMethod]
    public void Read_NotAnObject_ThrowsJsonException()
    {
        Assert.ThrowsExactly<JsonException>(
            () => JsonSerializer.Deserialize<KeyValuePair<string, string>>("[1]", Options()));
    }

    [TestMethod]
    public void Read_UnknownProperty_IsSkipped()
    {
        var read = JsonSerializer.Deserialize<KeyValuePair<string, string>>("""{"Extra":{"a":1},"Key":"k","Value":"v"}""", Options());

        Assert.AreEqual(new KeyValuePair<string, string>("k", "v"), read);
    }

    [TestMethod]
    public void UnsupportedCombination_ThrowsNotSupported()
    {
        Assert.ThrowsExactly<NotSupportedException>(
            () => JsonSerializer.Serialize(new KeyValuePair<int, int>(1, 2), Options()));
    }
}
