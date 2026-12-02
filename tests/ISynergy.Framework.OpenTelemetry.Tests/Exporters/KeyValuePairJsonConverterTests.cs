using ISynergy.Framework.OpenTelemetry.Sentry.Converters;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.Json;

namespace ISynergy.Framework.OpenTelemetry.Exporters.Tests;

[TestClass]
public class KeyValuePairJsonConverterTests
{
    private sealed record Payload(string Name, int Count);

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
    public void UnsupportedCombination_ThrowsNotSupported()
    {
        Assert.ThrowsExactly<NotSupportedException>(
            () => JsonSerializer.Serialize(new KeyValuePair<int, int>(1, 2), Options()));
    }
}
