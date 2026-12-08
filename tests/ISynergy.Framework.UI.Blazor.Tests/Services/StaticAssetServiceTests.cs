using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.UI.Services;
using Moq;
using System.Net;

namespace ISynergy.Framework.UI.Blazor.Tests.Services;

/// <summary>
/// Tests the asset URL guard and the cache use of <see cref="StaticAssetService"/>.
/// </summary>
[TestClass]
public class StaticAssetServiceTests
{
    private const string BaseAddress = "https://app.example/";

    /// <summary>
    /// Records every request that reaches the transport, so a test can prove that a rejected URL was never sent.
    /// </summary>
    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<Uri> RequestedUris { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUris.Add(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("asset") });
        }
    }

    private static (StaticAssetService Service, RecordingHandler Handler) CreateService(ICacheStorageService? cache = null)
    {
        var handler = new RecordingHandler();
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri(BaseAddress) };
        var service = new StaticAssetService(
            httpClient,
            new TestNavigationManager(BaseAddress, BaseAddress),
            cache);

        return (service, handler);
    }

    [TestMethod]
    [DataRow("/\\evil.example/path")]
    [DataRow("\\/evil.example/path")]
    [DataRow("//evil.example/path")]
    [DataRow("\\\\evil.example\\path")]
    [DataRow("https://evil.example/path")]
    public async Task GetAsync_UrlThatLeavesTheApplicationHost_IsRejectedBeforeSending(string assetUrl)
    {
        // Arrange
        var (service, handler) = CreateService();

        // Act
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAsync(assetUrl, useCache: false));

        // Assert
        Assert.AreEqual(0, handler.RequestedUris.Count);
    }

    [TestMethod]
    public async Task GetAsync_RelativeAssetPath_IsRequestedFromTheApplicationHost()
    {
        // Arrange
        var (service, handler) = CreateService();

        // Act
        var content = await service.GetAsync("assets/logo.svg", useCache: false);

        // Assert
        Assert.AreEqual("asset", content);
        Assert.AreEqual("app.example", handler.RequestedUris.Single().Host);
    }

    [TestMethod]
    public async Task GetAsync_CachedAsset_ReturnsTheCachedValueWithoutSending()
    {
        // Arrange
        var cache = new Mock<ICacheStorageService>();
        cache.Setup(c => c.GetAsync(It.IsAny<HttpRequestMessage>())).Returns(ValueTask.FromResult("cached"));
        var (service, handler) = CreateService(cache.Object);

        // Act
        var content = await service.GetAsync("assets/app.js");

        // Assert
        Assert.AreEqual("cached", content);
        Assert.AreEqual(0, handler.RequestedUris.Count);
    }

    [TestMethod]
    public async Task GetAsync_CacheMiss_DownloadsAndStoresTheAsset()
    {
        // Arrange
        var cache = new Mock<ICacheStorageService>();
        cache.Setup(c => c.GetAsync(It.IsAny<HttpRequestMessage>())).Returns(ValueTask.FromResult(string.Empty));
        cache.Setup(c => c.PutAndGetAsync(It.IsAny<HttpRequestMessage>(), It.IsAny<HttpResponseMessage>())).Returns(ValueTask.FromResult("stored"));
        var (service, handler) = CreateService(cache.Object);

        // Act
        var content = await service.GetAsync("assets/app.js");

        // Assert
        Assert.AreEqual("stored", content);
        Assert.AreEqual(1, handler.RequestedUris.Count);
    }
}
