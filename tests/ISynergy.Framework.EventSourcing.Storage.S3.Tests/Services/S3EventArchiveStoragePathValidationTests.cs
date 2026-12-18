using Amazon.Runtime;
using Amazon.S3;
using ISynergy.Framework.EventSourcing.Storage.S3.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.EventSourcing.Storage.S3.Tests.Services;

/// <summary>
/// Verifies that <see cref="S3EventArchiveStorage.DownloadEventsAsync"/> rejects object keys that are not plain
/// relative keys before any request reaches S3.
/// </summary>
[TestClass]
public class S3EventArchiveStoragePathValidationTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static S3EventArchiveStorage CreateStorage(AmazonS3Client client) =>
        new(client, "myapp", NullLogger<S3EventArchiveStorage>.Instance);

    private static AmazonS3Client CreateClient() =>
        new(new BasicAWSCredentials("fake-access-key", "fake-secret-key"),
            new AmazonS3Config { ServiceURL = "http://localhost:9999", ForcePathStyle = true });

    [TestMethod]
    [DataRow("../other-tenant/secret.json")]
    [DataRow("Order/../../secret.json")]
    [DataRow("Order/./streamId/1-2.json")]
    [DataRow("/Order/streamId/1-2.json")]
    [DataRow("Order//streamId/1-2.json")]
    [DataRow("Order\\streamId\\1-2.json")]
    [DataRow("s3://other-bucket/blob.json")]
    [DataRow("Order/streamId/1-2.json?versionId=evil")]
    [DataRow("Order/streamId/1-2.json#fragment")]
    [DataRow("Order/stream\r\nId/1-2.json")]
    [DataRow("Order/stream\0Id/1-2.json")]
    [DataRow("   ")]
    public async Task DownloadEventsAsync_UnsafeStoragePath_ThrowsArgumentException(string storagePath)
    {
        using var client = CreateClient();
        var storage = CreateStorage(client);

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => storage.DownloadEventsAsync(TenantId, storagePath, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task DownloadEventsAsync_KeyOverMaxLength_ThrowsArgumentException()
    {
        using var client = CreateClient();
        var storage = CreateStorage(client);
        var storagePath = new string('a', 1025) + ".json";

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => storage.DownloadEventsAsync(TenantId, storagePath, TestContext.CancellationToken));
    }

    public TestContext TestContext { get; set; }
}
