using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Azure.Core.Pipeline;
using Azure.Storage.Blobs;
using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.Models;
using ISynergy.Framework.EventSourcing.Storage.Azure.Serialization;
using ISynergy.Framework.EventSourcing.Storage.Azure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.EventSourcing.Storage.Azure.Tests.Services;

/// <summary>
/// Runs <see cref="AzureBlobEventArchiveStorage"/> against an in-memory stand-in for the Blob service that is plugged
/// into the SDK transport, so the storage logic is exercised without any network access.
/// </summary>
[TestClass]
public class AzureBlobEventArchiveStorageTransportTests
{
    private sealed class InMemoryBlobService : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Blobs { get; } = [];

        public List<string> CreatedContainers { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            var path = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));

            if (request.Method == HttpMethod.Put && uri.Query.Contains("restype=container", StringComparison.Ordinal))
            {
                if (CreatedContainers.Contains(path))
                    return Failure(HttpStatusCode.Conflict, "ContainerAlreadyExists");

                CreatedContainers.Add(path);
                return Success(HttpStatusCode.Created);
            }

            if (request.Method == HttpMethod.Put)
            {
                Blobs[path] = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
                return Success(HttpStatusCode.Created);
            }

            if (request.Method == HttpMethod.Get && Blobs.TryGetValue(path, out var content))
            {
                var response = Success(HttpStatusCode.OK);
                response.Content = new ByteArrayContent(content);
                response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                response.Content.Headers.LastModified = DateTimeOffset.UtcNow;
                response.Headers.Add("x-ms-blob-type", "BlockBlob");
                return response;
            }

            return Failure(HttpStatusCode.NotFound, "BlobNotFound");
        }

        private static HttpResponseMessage Success(HttpStatusCode status)
        {
            var response = new HttpResponseMessage(status) { Content = new ByteArrayContent([]) };
            response.Headers.ETag = new EntityTagHeaderValue("\"0x8DC0000000000000\"");
            response.Content.Headers.LastModified = DateTimeOffset.UtcNow;
            return response;
        }

        private static HttpResponseMessage Failure(HttpStatusCode status, string errorCode)
        {
            var response = new HttpResponseMessage(status) { Content = new ByteArrayContent([]) };
            response.Headers.Add("x-ms-error-code", errorCode);
            return response;
        }
    }

    private static readonly Guid TenantId = Guid.Parse("AAAAAAAA-1111-2222-3333-444444444444");
    private static readonly Guid StreamId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly IReadOnlyList<EventRecord> Events =
    [
        new(Guid.Parse("11111111-1111-1111-1111-111111111111"), TenantId, "Order", StreamId, 1, "OrderPlaced",
            "{\"a\":1}", "{\"m\":true}", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), "user-1", EventRecordTypes.DomainEvent),
        new(Guid.Parse("22222222-2222-2222-2222-222222222222"), TenantId, "Order", StreamId, 2, "OrderShipped",
            "{}", null, new DateTimeOffset(2026, 1, 2, 3, 4, 6, TimeSpan.Zero), null)
    ];

    private static (AzureBlobEventArchiveStorage Storage, InMemoryBlobService Service) CreateStorage()
    {
        var service = new InMemoryBlobService();
        var options = new BlobClientOptions { Transport = new HttpClientTransport(new HttpClient(service)) };
        options.Retry.MaxRetries = 0;
        var client = new BlobServiceClient(new Uri("https://archive.blob.test"), options);

        return (new AzureBlobEventArchiveStorage(client, NullLogger<AzureBlobEventArchiveStorage>.Instance), service);
    }

    private const string ContainerName = "aaaaaaaa-1111-2222-3333-444444444444";

    [TestMethod]
    public async Task UploadEventsAsync_Events_ReturnsTheStreamPathAndCreatesTheTenantContainer()
    {
        var (storage, service) = CreateStorage();

        var path = await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);

        Assert.AreEqual($"Order/{StreamId}/1-2.json", path);
        CollectionAssert.AreEqual(new[] { ContainerName }, service.CreatedContainers);
        Assert.IsTrue(service.Blobs.ContainsKey($"{ContainerName}/{path}"));
    }

    [TestMethod]
    public async Task UploadEventsAsync_Events_StoresTheEventsAsTheArchiveJson()
    {
        var (storage, service) = CreateStorage();

        var path = await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);

        var stored = Encoding.UTF8.GetString(service.Blobs[$"{ContainerName}/{path}"]);
        Assert.AreEqual(JsonSerializer.Serialize(Events, EventArchiveJsonContext.Default.IReadOnlyListEventRecord), stored);
    }

    [TestMethod]
    public async Task UploadEventsAsync_ContainerAlreadyExists_StillStoresTheBlob()
    {
        var (storage, service) = CreateStorage();
        await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);

        var path = await storage.UploadEventsAsync(TenantId, "Order", StreamId, 3, 4, Events, TestContext.CancellationToken);

        Assert.AreEqual($"Order/{StreamId}/3-4.json", path);
        Assert.HasCount(1, service.CreatedContainers);
        Assert.HasCount(2, service.Blobs);
    }

    [TestMethod]
    public async Task DownloadEventsAsync_AfterUpload_ReturnsTheUploadedEvents()
    {
        var (storage, _) = CreateStorage();
        var path = await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);

        var downloaded = await storage.DownloadEventsAsync(TenantId, path, TestContext.CancellationToken);

        CollectionAssert.AreEqual(Events.ToList(), downloaded.ToList());
    }

    [TestMethod]
    public async Task DownloadEventsAsync_ArchiveHoldsJsonNull_ReturnsAnEmptyList()
    {
        var (storage, service) = CreateStorage();
        service.Blobs[$"{ContainerName}/Order/empty.json"] = Encoding.UTF8.GetBytes("null");

        var downloaded = await storage.DownloadEventsAsync(TenantId, "Order/empty.json", TestContext.CancellationToken);

        Assert.IsEmpty(downloaded);
    }

    [TestMethod]
    public async Task DownloadEventsAsync_BlobDoesNotExist_ThrowsRequestFailedException()
    {
        var (storage, _) = CreateStorage();

        var exception = await Assert.ThrowsExactlyAsync<global::Azure.RequestFailedException>(
            () => storage.DownloadEventsAsync(TenantId, "Order/missing.json", TestContext.CancellationToken));

        Assert.AreEqual((int)HttpStatusCode.NotFound, exception.Status);
    }

    public TestContext TestContext { get; set; } = null!;
}
