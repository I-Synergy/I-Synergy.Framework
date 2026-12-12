using ISynergy.Framework.AspNetCore.Extensions;
using ISynergy.Framework.Core.Models.Results;
using ISynergy.Framework.Core.Serializers;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;

namespace ISynergy.Framework.AspNetCore.Tests.Extensions;

/// <summary>
/// Tests for the reflection-based <see cref="ResultExtensions"/> overloads that read a result envelope from an
/// <see cref="HttpResponseMessage"/> without source-generated metadata.
/// </summary>
[TestClass]
[RequiresUnreferencedCode("These tests call the reflection-based JSON serialization APIs of the library.")]
[RequiresDynamicCode("These tests call the reflection-based JSON serialization APIs of the library.")]
public class ResultExtensionsHttpResponseTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly string[] ExpectedMessages = ["boom"];
    private static readonly int[] ExpectedItems = [1, 2, 3];

    private static HttpResponseMessage Respond(string json) =>
        new(System.Net.HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [TestMethod]
    public async Task ToResult_Generic_ReadsTheSucceededEnvelope()
    {
        var json = JsonSerializer.Serialize(Result<int>.Success(42), DefaultJsonSerializers.CreateWeb());

        var result = await Respond(json).ToResult<int>(TestContext.CancellationToken);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.Succeeded);
    }

    [TestMethod]
    public async Task ToResult_NonGeneric_ReadsAFailedEnvelopeWithItsMessages()
    {
        var json = JsonSerializer.Serialize((Result)Result.Fail("boom"), DefaultJsonSerializers.CreateWeb());

        var result = await Respond(json).ToResult(TestContext.CancellationToken);

        Assert.IsNotNull(result);
        Assert.IsFalse(result.Succeeded);
        Assert.AreSequenceEqual(ExpectedMessages, result.Messages);
    }

    [TestMethod]
    public async Task ToResult_NullBody_ReturnsNull()
    {
        Assert.IsNull(await Respond("null").ToResult(TestContext.CancellationToken));
        Assert.IsNull(await Respond("null").ToResult<int>(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ToPaginatedResult_ReadsItemsAndPaging()
    {
        var json = JsonSerializer.Serialize(PaginatedResult<int>.Success([1, 2, 3], 3, 1, 10), DefaultJsonSerializers.CreateWeb());

        var result = await Respond(json).ToPaginatedResult<int>(TestContext.CancellationToken);

        Assert.IsNotNull(result);
        Assert.AreSequenceEqual(ExpectedItems, result.Data!);
    }

    [TestMethod]
    public async Task ToResult_InvalidJson_ThrowsJsonException()
    {
        await Assert.ThrowsExactlyAsync<JsonException>(() => Respond("{ not json").ToResult(TestContext.CancellationToken));
    }
}
