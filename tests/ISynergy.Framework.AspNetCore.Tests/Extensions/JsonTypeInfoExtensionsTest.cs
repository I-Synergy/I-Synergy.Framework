using ISynergy.Framework.AspNetCore.Extensions;
using ISynergy.Framework.Core.Models.Results;
using ISynergy.Framework.Core.Serializers;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.AspNetCore.Tests.Extensions;

[JsonSerializable(typeof(Result))]
[JsonSerializable(typeof(Result<int>))]
[JsonSerializable(typeof(PaginatedResult<int>))]
[JsonSerializable(typeof(Probe))]
internal sealed partial class TestJsonContext : JsonSerializerContext
{
}

internal sealed record Probe(string Name, int Count);

[TestClass]
public class JsonTypeInfoExtensionsTest
{
    private static readonly int[] ExpectedItems = [1, 2, 3];

    public TestContext TestContext { get; set; } = null!;

    private static HttpResponseMessage Respond(string json) =>
        new(System.Net.HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [TestMethod]
    public async Task ToResult_WithTypeInfo_DeserializesEnvelope()
    {
        var json = JsonSerializer.Serialize(Result<int>.Success(42), TestJsonContext.Default.ResultInt32);

        var result = await Respond(json).ToResult(TestJsonContext.Default.ResultInt32, TestContext.CancellationToken);

        // Result<T>.Data is get-only, so System.Text.Json does not populate it (same for the reflection path);
        // only the envelope is asserted here.
        Assert.IsNotNull(result);
        Assert.IsTrue(result.Succeeded);
    }

    [TestMethod]
    public async Task ToResult_NonGeneric_WithTypeInfo_RoundTrips()
    {
        var json = JsonSerializer.Serialize(Result.Success(), TestJsonContext.Default.Result);

        var result = await Respond(json).ToResult(TestJsonContext.Default.Result, TestContext.CancellationToken);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.Succeeded);
    }

    [TestMethod]
    public async Task ToPaginatedResult_WithTypeInfo_RoundTrips()
    {
        var json = JsonSerializer.Serialize(PaginatedResult<int>.Success([1, 2, 3], 3, 1, 10), TestJsonContext.Default.PaginatedResultInt32);

        var result = await Respond(json).ToPaginatedResult(TestJsonContext.Default.PaginatedResultInt32, TestContext.CancellationToken);

        Assert.IsNotNull(result);
        Assert.AreSequenceEqual(ExpectedItems, result.Data!);
    }

    [TestMethod]
    public async Task ReadAsAsync_WithTypeInfo_DeserializesContent()
    {
        using var content = new StringContent("""{"Name":"a","Count":2}""");

        var probe = await content.ReadAsAsync(TestJsonContext.Default.Probe, TestContext.CancellationToken);

        Assert.AreEqual(new Probe("a", 2), probe);
    }

    [TestMethod]
    public void ApplyDefaultJsonSerializerOptions_WithContext_SetsResolverAndWebSettings()
    {
        var options = new JsonSerializerOptions();

        options.ApplyDefaultJsonSerializerOptions(TestJsonContext.Default);

        Assert.AreSame(TestJsonContext.Default, options.TypeInfoResolver);
        Assert.AreEqual(JsonNamingPolicy.CamelCase, options.PropertyNamingPolicy);
        Assert.IsTrue(options.PropertyNameCaseInsensitive);
    }
}
