using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NugetUnlister.Abstractions;
using NugetUnlister.Extensions;
using NugetUnlister.Options;
using System.Net;
using System.Text;

namespace NugetUnlister;

[TestClass]
public class NugetServiceTests
{
    private static readonly string[] ExpectedVersions = ["1.0.0", "2.0.0"];

    public TestContext TestContext { get; set; } = null!;

    private sealed class StubHandler(HttpStatusCode statusCode, string content) : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }
        public HttpMethod? Method { get; private set; }
        public string? ApiKeyHeader { get; private set; }
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            RequestUri = request.RequestUri;
            Method = request.Method;
            if (request.Headers.TryGetValues("X-NuGet-ApiKey", out var values))
                ApiKeyHeader = string.Join(",", values);
            return Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static ServiceProvider CreateProvider(StubHandler handler, string? apiKey = null)
    {
        var values = new Dictionary<string, string?>();
        if (apiKey is not null)
            values["NugetOptions:ApiKey"] = apiKey;

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        var services = new ServiceCollection();
        services.AddNugetServiceIntegrations(configuration);
        services.AddSingleton<IHttpClientFactory>(new StubFactory(handler));
        return services.BuildServiceProvider();
    }

    [TestMethod]
    public void AddNugetServiceIntegrations_ReadsTheApiKeyFromConfiguration()
    {
        using var provider = CreateProvider(new StubHandler(HttpStatusCode.OK, "{}"), "secret");

        Assert.AreEqual("secret", provider.GetRequiredService<IOptions<NugetOptions>>().Value.ApiKey);
    }

    [TestMethod]
    public void AddNugetServiceIntegrations_WithoutApiKey_UsesAnEmptyKey()
    {
        using var provider = CreateProvider(new StubHandler(HttpStatusCode.OK, "{}"));

        Assert.AreEqual(string.Empty, provider.GetRequiredService<IOptions<NugetOptions>>().Value.ApiKey);
    }

    [TestMethod]
    public async Task GetIndexAsync_ReturnsTheVersionsFromTheIndex()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"versions":["1.0.0","2.0.0"]}""");
        using var provider = CreateProvider(handler);

        var response = await provider.GetRequiredService<INugetService>().GetIndexAsync("My.Package", TestContext.CancellationToken);

        Assert.IsNotNull(response);
        Assert.AreSequenceEqual(ExpectedVersions, response.Versions);
        Assert.AreEqual("https://api.nuget.org/v3-flatcontainer/my.package/index.json", handler.RequestUri?.ToString());
    }

    [TestMethod]
    public async Task GetIndexAsync_WhenTheRequestFails_ReturnsNull()
    {
        using var provider = CreateProvider(new StubHandler(HttpStatusCode.NotFound, "{}"));

        Assert.IsNull(await provider.GetRequiredService<INugetService>().GetIndexAsync("Missing", TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ListVersionAsync_MapsEveryVersionToAPackageVersion()
    {
        using var provider = CreateProvider(new StubHandler(HttpStatusCode.OK, """{"versions":["1.0.0","2.0.0"]}"""));

        var versions = await provider.GetRequiredService<INugetService>().ListVersionAsync("My.Package", TestContext.CancellationToken);

        Assert.HasCount(2, versions);
        Assert.AreEqual("2.0.0", versions[1].Version);
    }

    [TestMethod]
    public async Task ListVersionAsync_WhenThePackageIsUnknown_ReturnsAnEmptyList()
    {
        using var provider = CreateProvider(new StubHandler(HttpStatusCode.NotFound, "{}"));

        Assert.IsEmpty(await provider.GetRequiredService<INugetService>().ListVersionAsync("Missing", TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task UnlistPackageAsync_SendsDeleteToTheExactUriWithTheApiKeyHeader()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        using var provider = CreateProvider(handler, "secret");

        await provider.GetRequiredService<INugetService>().UnlistPackageAsync("My.Package", "1.2.3-beta.1", TestContext.CancellationToken);

        Assert.AreEqual(1, handler.CallCount);
        Assert.AreEqual(HttpMethod.Delete, handler.Method);
        Assert.AreEqual("https://www.nuget.org/api/v2/package/My.Package/1.2.3-beta.1", handler.RequestUri?.ToString());
        Assert.AreEqual("secret", handler.ApiKeyHeader);
        Assert.DoesNotContain("secret", handler.RequestUri?.ToString() ?? string.Empty);
    }

    [TestMethod]
    [DataRow("Foo -src https://evil.example")]
    [DataRow("Foo;rm")]
    [DataRow("../x")]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("Foo\n")]
    [DataRow("Foo/Bar")]
    public async Task UnlistPackageAsync_WithAnInvalidPackageId_ThrowsArgumentExceptionAndSendsNoRequest(string packageId)
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        using var provider = CreateProvider(handler, "secret");

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            provider.GetRequiredService<INugetService>().UnlistPackageAsync(packageId, "1.0.0", TestContext.CancellationToken));

        Assert.AreEqual(0, handler.CallCount);
    }

    [TestMethod]
    public async Task UnlistPackageAsync_WithAPackageIdLongerThan100Characters_ThrowsArgumentException()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        using var provider = CreateProvider(handler, "secret");

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            provider.GetRequiredService<INugetService>().UnlistPackageAsync(new string('a', 101), "1.0.0", TestContext.CancellationToken));

        Assert.AreEqual(0, handler.CallCount);
    }

    [TestMethod]
    [DataRow("1.0.0 -src https://evil.example")]
    [DataRow("[1.0.0]")]
    [DataRow("1.0.0/../../x")]
    [DataRow("")]
    [DataRow("latest")]
    public async Task UnlistPackageAsync_WithAnInvalidVersion_ThrowsArgumentExceptionAndSendsNoRequest(string version)
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        using var provider = CreateProvider(handler, "secret");

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            provider.GetRequiredService<INugetService>().UnlistPackageAsync("My.Package", version, TestContext.CancellationToken));

        Assert.AreEqual(0, handler.CallCount);
    }

    [TestMethod]
    public async Task UnlistPackageAsync_WithAnEmptyApiKey_ThrowsInvalidOperationExceptionAndSendsNoRequest()
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        using var provider = CreateProvider(handler);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            provider.GetRequiredService<INugetService>().UnlistPackageAsync("My.Package", "1.0.0", TestContext.CancellationToken));

        Assert.AreEqual(0, handler.CallCount);
    }

    [TestMethod]
    public async Task UnlistPackageAsync_WhenTheRequestFails_ThrowsWithoutEchoingTheApiKey()
    {
        var handler = new StubHandler(HttpStatusCode.Forbidden, "{}");
        using var provider = CreateProvider(handler, "secret");

        var exception = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            provider.GetRequiredService<INugetService>().UnlistPackageAsync("My.Package", "1.0.0", TestContext.CancellationToken));

        Assert.DoesNotContain("secret", exception.Message);
    }
}
