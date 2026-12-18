using Azure.Storage.Blobs;
using ISynergy.Framework.EventSourcing.Storage.Azure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.EventSourcing.Storage.Azure.Tests.Services;

/// <summary>
/// Verifies that <see cref="AzureBlobEventArchiveStorage.DownloadEventsAsync"/> rejects storage paths that are not
/// plain relative blob paths before any request reaches the Blob service.
/// </summary>
[TestClass]
public class AzureBlobEventArchiveStoragePathValidationTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static AzureBlobEventArchiveStorage CreateStorage() =>
        new(new BlobServiceClient("UseDevelopmentStorage=true"), NullLogger<AzureBlobEventArchiveStorage>.Instance);

    [TestMethod]
    [DataRow("../other-tenant/secret.json")]
    [DataRow("Order/../../secret.json")]
    [DataRow("Order/./streamId/1-2.json")]
    [DataRow("/Order/streamId/1-2.json")]
    [DataRow("Order//streamId/1-2.json")]
    [DataRow("Order\\streamId\\1-2.json")]
    [DataRow("https://evil.example/blob.json")]
    [DataRow("C:/secret.json")]
    [DataRow("Order/streamId/1-2.json?sv=evil")]
    [DataRow("Order/streamId/1-2.json#fragment")]
    [DataRow("Order/stream\r\nId/1-2.json")]
    [DataRow("Order/stream\0Id/1-2.json")]
    [DataRow("   ")]
    public async Task DownloadEventsAsync_UnsafeStoragePath_ThrowsArgumentException(string storagePath)
    {
        var storage = CreateStorage();

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => storage.DownloadEventsAsync(TenantId, storagePath, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task DownloadEventsAsync_PathOverMaxLength_ThrowsArgumentException()
    {
        var storage = CreateStorage();
        var storagePath = new string('a', 1025) + ".json";

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => storage.DownloadEventsAsync(TenantId, storagePath, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task DownloadEventsAsync_NullPath_ThrowsArgumentException()
    {
        var storage = CreateStorage();

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => storage.DownloadEventsAsync(TenantId, null!, TestContext.CancellationToken));
    }

    public TestContext TestContext { get; set; }
}
