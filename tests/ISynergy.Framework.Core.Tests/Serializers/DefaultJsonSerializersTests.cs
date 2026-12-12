using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace ISynergy.Framework.Core.Serializers;

[TestClass]
[RequiresUnreferencedCode("These tests exercise the reflection-based DefaultJsonSerializers options and System.Text.Json serializer paths.")]
[RequiresDynamicCode("These tests exercise the reflection-based DefaultJsonSerializers options and System.Text.Json serializer paths.")]
public class DefaultJsonSerializersTests
{
    private static JsonElement StatusOf(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.EnumerateObject()
            .First(p => string.Equals(p.Name, "status", StringComparison.OrdinalIgnoreCase))
            .Value
            .Clone();
    }

    [TestMethod]
    public void CreateWeb_WritesEnumAsString()
    {
        var json = JsonSerializer.Serialize(new SerializerPayload { Status = SerializerStatus.Active }, DefaultJsonSerializers.CreateWeb());

        Assert.AreEqual("Active", StatusOf(json).GetString());
    }

    [TestMethod]
    public void CreateDefault_WritesEnumAsString()
    {
        var json = JsonSerializer.Serialize(new SerializerPayload { Status = SerializerStatus.Retired }, DefaultJsonSerializers.CreateDefault());

        Assert.AreEqual("Retired", StatusOf(json).GetString());
    }

    [TestMethod]
    public void WithContext_OptedIn_WritesSameEnumJsonAsCreateWeb()
    {
        var payload = new SerializerPayload { Status = SerializerStatus.Active, Name = "a" };

        var reflectionJson = JsonSerializer.Serialize(payload, DefaultJsonSerializers.CreateWeb());
        var contextJson = JsonSerializer.Serialize(payload, DefaultJsonSerializers.WithContext(OptedInJsonContext.Default, web: true));

        Assert.AreEqual(StatusOf(reflectionJson).GetRawText(), StatusOf(contextJson).GetRawText());
        Assert.AreEqual("\"Active\"", StatusOf(contextJson).GetRawText());
    }

    [TestMethod]
    public void WithContext_OptedIn_ReadsStringEnum()
    {
        var options = DefaultJsonSerializers.WithContext(OptedInJsonContext.Default, web: true);

        var payload = JsonSerializer.Deserialize<SerializerPayload>("""{"status":"Retired","name":"b"}""", options);

        Assert.IsNotNull(payload);
        Assert.AreEqual(SerializerStatus.Retired, payload.Status);
        Assert.AreEqual("b", payload.Name);
    }

    [TestMethod]
    public void WithContext_NotOptedIn_WritesEnumAsNumber()
    {
        var options = DefaultJsonSerializers.WithContext(NotOptedInJsonContext.Default, web: true);

        var json = JsonSerializer.Serialize(new SerializerPayload { Status = SerializerStatus.Active }, options);

        Assert.AreEqual(1, StatusOf(json).GetInt32());
    }

    [TestMethod]
    public void WithContext_NotOptedIn_RejectsStringEnum()
    {
        var options = DefaultJsonSerializers.WithContext(NotOptedInJsonContext.Default, web: true);

        Assert.ThrowsExactly<JsonException>(() =>
            JsonSerializer.Deserialize<SerializerPayload>("""{"status":"Active"}""", options));
    }
}
