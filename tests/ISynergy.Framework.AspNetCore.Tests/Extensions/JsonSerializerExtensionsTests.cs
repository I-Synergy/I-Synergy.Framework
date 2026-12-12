using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.AspNetCore.Tests.Extensions;

/// <summary>
/// Tests for <see cref="JsonSerializerExtensions"/>: the default web serializer settings applied to plain, MVC and
/// Minimal API JSON options.
/// </summary>
[TestClass]
[RequiresUnreferencedCode("These tests call the reflection-based JSON serialization APIs of the library.")]
[RequiresDynamicCode("These tests call the reflection-based JSON serialization APIs of the library.")]
public class JsonSerializerExtensionsTests
{
    private sealed class MarkerConverter : JsonConverter<int>
    {
        public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetInt32();

        public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
    }

    private static void AssertWebDefaults(JsonSerializerOptions options)
    {
        Assert.AreEqual(JsonNamingPolicy.CamelCase, options.PropertyNamingPolicy);
        Assert.AreEqual(JsonNamingPolicy.CamelCase, options.DictionaryKeyPolicy);
        Assert.IsTrue(options.PropertyNameCaseInsensitive);
        Assert.AreEqual(JsonNumberHandling.AllowReadingFromString, options.NumberHandling);
        Assert.AreEqual(JsonCommentHandling.Skip, options.ReadCommentHandling);
        Assert.AreEqual(JsonIgnoreCondition.Never, options.DefaultIgnoreCondition);
        Assert.IsTrue(options.WriteIndented);
        Assert.IsNull(options.ReferenceHandler);
    }

    [TestMethod]
    public void ApplyDefaultJsonSerializerOptions_PlainOptions_AppliesWebSettings()
    {
        var options = new JsonSerializerOptions();

        options.ApplyDefaultJsonSerializerOptions();

        AssertWebDefaults(options);
    }

    [TestMethod]
    public void ApplyDefaultJsonSerializerOptions_PlainOptions_ReplacesExistingConverters()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new MarkerConverter());

        options.ApplyDefaultJsonSerializerOptions();

        Assert.DoesNotContain(c => c is MarkerConverter, options.Converters);
        Assert.Contains(c => c is JsonStringEnumConverter, options.Converters);
    }

    [TestMethod]
    public void ApplyDefaultJsonSerializerOptions_PlainOptions_SerializesCamelCaseWithEnumAsString()
    {
        var options = new JsonSerializerOptions();
        options.ApplyDefaultJsonSerializerOptions();

        var json = JsonSerializer.Serialize(new Payload { DisplayName = "x", Kind = PayloadKinds.Second }, options);

        Assert.Contains("\"displayName\": \"x\"", json);
        Assert.Contains("\"kind\": \"Second\"", json);
    }

    [TestMethod]
    public void ApplyDefaultJsonSerializerOptions_MvcOptions_AppliesWebSettingsToTheSerializerOptions()
    {
        var options = new Microsoft.AspNetCore.Mvc.JsonOptions();

        options.ApplyDefaultJsonSerializerOptions();

        AssertWebDefaults(options.JsonSerializerOptions);
    }

    [TestMethod]
    public void ApplyDefaultJsonSerializerOptions_MinimalApiOptions_AppliesWebSettingsToTheSerializerOptions()
    {
        var options = new Microsoft.AspNetCore.Http.Json.JsonOptions();

        options.ApplyDefaultJsonSerializerOptions();

        AssertWebDefaults(options.SerializerOptions);
    }

    [TestMethod]
    public void ApplyDefaultJsonSerializerOptions_WithContext_UsesTheContextAsResolver()
    {
        var options = new JsonSerializerOptions();

        options.ApplyDefaultJsonSerializerOptions(TestJsonContext.Default);

        Assert.AreSame(TestJsonContext.Default, options.TypeInfoResolver);
        AssertWebDefaults(options);
    }

    [TestMethod]
    public void ApplyDefaultJsonSerializerOptions_WithNullContext_ThrowsArgumentNullException()
    {
        var options = new JsonSerializerOptions();

        Assert.ThrowsExactly<ArgumentNullException>(() => options.ApplyDefaultJsonSerializerOptions(null!));
    }

    [TestMethod]
    public void ApplyDefaultJsonSerializerOptions_MvcOptionsWithContext_UsesTheContextAsResolver()
    {
        var options = new Microsoft.AspNetCore.Mvc.JsonOptions();

        options.ApplyDefaultJsonSerializerOptions(TestJsonContext.Default);

        Assert.AreSame(TestJsonContext.Default, options.JsonSerializerOptions.TypeInfoResolver);
        AssertWebDefaults(options.JsonSerializerOptions);
    }

    [TestMethod]
    public void ApplyDefaultJsonSerializerOptions_MinimalApiOptionsWithContext_UsesTheContextAsResolver()
    {
        var options = new Microsoft.AspNetCore.Http.Json.JsonOptions();

        options.ApplyDefaultJsonSerializerOptions(TestJsonContext.Default);

        Assert.AreSame(TestJsonContext.Default, options.SerializerOptions.TypeInfoResolver);
        AssertWebDefaults(options.SerializerOptions);
    }

    [TestMethod]
    public void ConfigureDefaultJsonSerialization_WithContext_ConfiguresTheMinimalApiOptions()
    {
        var services = new ServiceCollection();

        var returned = services.ConfigureDefaultJsonSerialization(TestJsonContext.Default);

        Assert.AreSame(services, returned);
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value;
        Assert.AreSame(TestJsonContext.Default, options.SerializerOptions.TypeInfoResolver);
        AssertWebDefaults(options.SerializerOptions);
    }

    [TestMethod]
    public void ConfigureDefaultJsonSerialization_WithNullContext_ThrowsArgumentNullException()
    {
        var services = new ServiceCollection();

        Assert.ThrowsExactly<ArgumentNullException>(() => services.ConfigureDefaultJsonSerialization(null!));
    }

    [TestMethod]
    public void ConfigureDefaultJsonSerialization_WithoutContext_ConfiguresTheMinimalApiOptionsAndLeavesMvcAlone()
    {
        var services = new ServiceCollection();

        var returned = services.ConfigureDefaultJsonSerialization();

        Assert.AreSame(services, returned);
        using var provider = services.BuildServiceProvider();
        var minimal = provider.GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value;
        AssertWebDefaults(minimal.SerializerOptions);
        Assert.DoesNotContain(d => d.ServiceType == typeof(IConfigureOptions<Microsoft.AspNetCore.Mvc.JsonOptions>), services);
    }

    public enum PayloadKinds
    {
        First,
        Second,
    }

    public sealed class Payload
    {
        public string DisplayName { get; set; } = string.Empty;

        public PayloadKinds Kind { get; set; }
    }
}
