using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Amazon.Runtime;
using Amazon.S3;
using ISynergy.Framework.EventSourcing.Enumerations;
using ISynergy.Framework.EventSourcing.Models;
using ISynergy.Framework.EventSourcing.Storage.S3.Options;
using ISynergy.Framework.EventSourcing.Storage.S3.Serialization;
using ISynergy.Framework.EventSourcing.Storage.S3.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.EventSourcing.Storage.S3.Tests.Services;

/// <summary>
/// Runs <see cref="S3EventArchiveStorage"/> against an in-memory stand-in for S3 that is plugged into the SDK's HTTP
/// client factory, so the storage logic is exercised without any network access.
/// </summary>
[TestClass]
public class S3EventArchiveStorageTransportTests
{
    private sealed class InMemoryS3Service : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Objects { get; } = [];

        public List<string> CreatedBuckets { get; } = [];

        public int BucketRequests { get; private set; }

        public bool DenyBucketCreation { get; set; }

        public List<string?> ObjectRequestOwners { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = Uri.UnescapeDataString(request.RequestUri!.AbsolutePath.Trim('/'));

            if (request.Method == HttpMethod.Put && !path.Contains('/', StringComparison.Ordinal))
            {
                BucketRequests++;

                if (DenyBucketCreation)
                    return Failure(HttpStatusCode.Forbidden, "AccessDenied");

                if (CreatedBuckets.Contains(path))
                    return Failure(HttpStatusCode.Conflict, "BucketAlreadyOwnedByYou");

                CreatedBuckets.Add(path);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) };
            }

            ObjectRequestOwners.Add(request.Headers.TryGetValues("x-amz-expected-bucket-owner", out var owners) ? owners.Single() : null);

            if (request.Method == HttpMethod.Put)
            {
                var stored = Unchunk(request, await request.Content!.ReadAsByteArrayAsync(cancellationToken));
                Objects[path] = stored;
                var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) };
                response.Headers.ETag = ETagOf(stored);
                return response;
            }

            if (request.Method == HttpMethod.Get && Objects.TryGetValue(path, out var content))
            {
                var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) };
                response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                response.Content.Headers.LastModified = DateTimeOffset.UtcNow;
                response.Headers.ETag = ETagOf(content);
                return response;
            }

            return Failure(HttpStatusCode.NotFound, "NoSuchKey");
        }

        // The SDK checks a downloaded body against the MD5 in the ETag, as S3 does for objects that are not multipart.
        private static EntityTagHeaderValue ETagOf(byte[] content) =>
            new($"\"{Convert.ToHexStringLower(System.Security.Cryptography.MD5.HashData(content))}\"");

        private static HttpResponseMessage Failure(HttpStatusCode status, string code) =>
            new(status)
            {
                Content = new StringContent(
                    $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><Error><Code>{code}</Code><Message>{code}</Message><RequestId>1</RequestId></Error>",
                    Encoding.UTF8,
                    "application/xml")
            };

        // The SDK may send the body as aws-chunked: "<hex size>[;signature]\r\n<data>\r\n ... 0\r\n<trailers>".
        private static byte[] Unchunk(HttpRequestMessage request, byte[] body)
        {
            if (!request.Content!.Headers.ContentEncoding.Contains("aws-chunked"))
                return body;

            using var result = new MemoryStream();
            var position = 0;
            while (position < body.Length)
            {
                var lineEnd = Array.IndexOf(body, (byte)'\r', position);
                var header = Encoding.ASCII.GetString(body, position, lineEnd - position);
                var size = Convert.ToInt32(header.Split(';')[0], 16);
                if (size == 0)
                    break;

                position = lineEnd + 2;
                result.Write(body, position, size);
                position += size + 2;
            }

            return result.ToArray();
        }
    }

    private sealed class FixedHttpClientFactory(HttpMessageHandler handler) : HttpClientFactory
    {
        public override HttpClient CreateHttpClient(IClientConfig clientConfig) => new(handler, disposeHandler: false);

        public override bool DisposeHttpClientsAfterUse(IClientConfig clientConfig) => false;
    }

    private static readonly Guid TenantId = Guid.Parse("AAAAAAAA-1111-2222-3333-444444444444");
    private static readonly Guid StreamId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private const string BucketName = "archive-aaaaaaaa-1111-2222-3333-444444444444";

    private static readonly IReadOnlyList<EventRecord> Events =
    [
        new(Guid.Parse("11111111-1111-1111-1111-111111111111"), TenantId, "Order", StreamId, 1, "OrderPlaced",
            "{\"a\":1}", "{\"m\":true}", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), "user-1", EventRecordTypes.DomainEvent),
        new(Guid.Parse("22222222-2222-2222-2222-222222222222"), TenantId, "Order", StreamId, 2, "OrderShipped",
            "{}", null, new DateTimeOffset(2026, 1, 2, 3, 4, 6, TimeSpan.Zero), null)
    ];

    private static (S3EventArchiveStorage Storage, InMemoryS3Service Service, AmazonS3Client Client) CreateStorage(string? expectedBucketOwner = null)
    {
        var service = new InMemoryS3Service();
        var config = new AmazonS3Config
        {
            ServiceURL = "https://s3.archive.test",
            ForcePathStyle = true,
            HttpClientFactory = new FixedHttpClientFactory(service),
            MaxErrorRetry = 0
        };
        var client = new AmazonS3Client(new BasicAWSCredentials("fake-access-key", "fake-secret-key"), config);

        return (new S3EventArchiveStorage(client, "archive", NullLogger<S3EventArchiveStorage>.Instance,
            new S3EventArchiveStorageOptions { ExpectedBucketOwner = expectedBucketOwner }), service, client);
    }

    [TestMethod]
    [DataRow("111122223333")]
    [DataRow(null)]
    public async Task ObjectRequests_ExpectedBucketOwner_IsSentOnUploadAndDownload(string? owner)
    {
        var (storage, service, client) = CreateStorage(owner);
        using var _ = client;

        var key = await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);
        await storage.DownloadEventsAsync(TenantId, key, TestContext.CancellationToken);

        Assert.AreSequenceEqual(new[] { owner, owner }, service.ObjectRequestOwners);
    }

    [TestMethod]
    public async Task UploadEventsAsync_Events_ReturnsTheStreamKeyAndCreatesTheTenantBucket()
    {
        var (storage, service, client) = CreateStorage();
        using var _ = client;

        var key = await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);

        Assert.AreEqual($"Order/{StreamId}/1-2.json", key);
        Assert.AreSequenceEqual(new[] { BucketName }, service.CreatedBuckets);
        Assert.IsTrue(service.Objects.ContainsKey($"{BucketName}/{key}"));
    }

    [TestMethod]
    public async Task UploadEventsAsync_Events_StoresTheEventsAsTheArchiveJson()
    {
        var (storage, service, client) = CreateStorage();
        using var _ = client;

        var key = await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);

        var stored = Encoding.UTF8.GetString(service.Objects[$"{BucketName}/{key}"]);
        Assert.AreEqual(JsonSerializer.Serialize(Events, EventArchiveJsonContext.Default.IReadOnlyListEventRecord), stored);
    }

    [TestMethod]
    public async Task UploadEventsAsync_BucketAlreadyOwned_StillStoresTheObject()
    {
        var (storage, service, client) = CreateStorage();
        using var _ = client;
        await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);

        var key = await storage.UploadEventsAsync(TenantId, "Order", StreamId, 3, 4, Events, TestContext.CancellationToken);

        Assert.AreEqual($"Order/{StreamId}/3-4.json", key);
        Assert.HasCount(1, service.CreatedBuckets);
        Assert.HasCount(2, service.Objects);
    }

    [TestMethod]
    public async Task UploadEventsAsync_RepeatedUploads_RequestsTheBucketOnce()
    {
        var (storage, service, client) = CreateStorage();
        using var _ = client;

        await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);
        await storage.UploadEventsAsync(TenantId, "Order", StreamId, 3, 4, Events, TestContext.CancellationToken);

        Assert.AreEqual(1, service.BucketRequests);
    }

    [TestMethod]
    public async Task UploadEventsAsync_CallerMayNotCreateBuckets_StillStoresTheObject()
    {
        // A bucket provisioned out of band must not make every archive fail for a caller without create rights.
        var (storage, service, client) = CreateStorage();
        using var _ = client;
        service.DenyBucketCreation = true;

        var key = await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);

        Assert.AreEqual($"Order/{StreamId}/1-2.json", key);
        Assert.IsTrue(service.Objects.ContainsKey($"{BucketName}/{key}"));
    }

    [TestMethod]
    public async Task DownloadEventsAsync_AfterUpload_ReturnsTheUploadedEvents()
    {
        var (storage, _, client) = CreateStorage();
        using var _ = client;
        var key = await storage.UploadEventsAsync(TenantId, "Order", StreamId, 1, 2, Events, TestContext.CancellationToken);

        var downloaded = await storage.DownloadEventsAsync(TenantId, key, TestContext.CancellationToken);

        Assert.AreSequenceEqual(Events.ToList(), downloaded.ToList());
    }

    [TestMethod]
    public async Task DownloadEventsAsync_ArchiveHoldsJsonNull_ReturnsAnEmptyList()
    {
        var (storage, service, client) = CreateStorage();
        using var _ = client;
        service.Objects[$"{BucketName}/Order/empty.json"] = Encoding.UTF8.GetBytes("null");

        var downloaded = await storage.DownloadEventsAsync(TenantId, "Order/empty.json", TestContext.CancellationToken);

        Assert.IsEmpty(downloaded);
    }

    [TestMethod]
    public async Task DownloadEventsAsync_ObjectDoesNotExist_ThrowsNoSuchKey()
    {
        var (storage, _, client) = CreateStorage();
        using var _ = client;

        var exception = await Assert.ThrowsExactlyAsync<Amazon.S3.Model.NoSuchKeyException>(
            () => storage.DownloadEventsAsync(TenantId, "Order/missing.json", TestContext.CancellationToken));

        Assert.AreEqual("NoSuchKey", exception.ErrorCode);
    }

    public TestContext TestContext { get; set; } = null!;
}
