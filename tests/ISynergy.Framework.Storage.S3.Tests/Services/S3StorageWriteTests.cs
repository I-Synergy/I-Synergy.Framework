using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using ISynergy.Framework.Storage.Abstractions.Models;
using ISynergy.Framework.Storage.S3.Options;
using ISynergy.Framework.Storage.S3.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using OptionsX = Microsoft.Extensions.Options.Options;

namespace ISynergy.Framework.Storage.S3.Tests.Services;

/// <summary>
/// Write-path behaviour of <see cref="S3StorageService"/> with a mocked <see cref="IAmazonS3"/>:
/// conditional writes, the fallback for servers without them, and object key escaping.
/// </summary>
[TestClass]
public class S3StorageWriteTests
{
    private const string Bucket = "documents";

    private readonly Mock<IAmazonS3> _client = new();
    private readonly List<PutObjectRequest> _puts = [];

    public S3StorageWriteTests()
    {
        _client
            .Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback<PutObjectRequest, CancellationToken>((request, _) => _puts.Add(request))
            .ReturnsAsync((PutObjectResponse)null!);

        // By default the object does not exist.
        _client
            .Setup(c => c.GetObjectMetadataAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("missing", ErrorType.Sender, "NotFound", "request", HttpStatusCode.NotFound));
    }

    [TestMethod]
    public async Task UploadFileAsync_Overwrite_SendsNoConditionAndDoesNotCheck()
    {
        var service = CreateService();

        _ = await service.UploadFileAsync(new UploadFileRequest("conn", Bucket, [1], "text/plain", "file.txt", "folder", Overwrite: true), TestContext.CancellationToken);

        Assert.IsNull(_puts.Single().IfNoneMatch);
        _client.Verify(c => c.GetObjectMetadataAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UploadFileAsync_WithoutOverwrite_ChecksThenSendsIfNoneMatch()
    {
        var service = CreateService();

        _ = await service.UploadFileAsync(new UploadFileRequest("conn", Bucket, [1], "text/plain", "file.txt", "folder", Overwrite: false), TestContext.CancellationToken);

        Assert.AreEqual("*", _puts.Single().IfNoneMatch);
        _client.Verify(c => c.GetObjectMetadataAsync(Bucket, "folder/file.txt", It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task UploadFileAsync_WithoutOverwrite_ObjectExists_ThrowsWithoutWriting()
    {
        // A server that ignores If-None-Match must still refuse: the check is the guard.
        _client
            .Setup(c => c.GetObjectMetadataAsync(Bucket, "folder/file.txt", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetObjectMetadataResponse());

        var service = CreateService();

        await Assert.ThrowsAsync<IOException>(() =>
            service.UploadFileAsync(new UploadFileRequest("conn", Bucket, [1], "text/plain", "file.txt", "folder", Overwrite: false), TestContext.CancellationToken));

        _client.Verify(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow(HttpStatusCode.PreconditionFailed)]
    [DataRow(HttpStatusCode.Conflict)]
    public async Task UploadFileAsync_WithoutOverwrite_ConflictingWrite_ThrowsIOException(HttpStatusCode status)
    {
        _client
            .Setup(c => c.PutObjectAsync(It.Is<PutObjectRequest>(r => r.IfNoneMatch == "*"), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("conflict", ErrorType.Sender, "PreconditionFailed", "request", status));

        var service = CreateService();

        await Assert.ThrowsAsync<IOException>(() =>
            service.UploadFileAsync(new UploadFileRequest("conn", Bucket, [1], "text/plain", "file.txt", "folder", Overwrite: false), TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task UploadFileAsync_WithoutOverwrite_ServerRejectsConditionalWrite_WritesUnconditionally()
    {
        _client
            .Setup(c => c.PutObjectAsync(It.Is<PutObjectRequest>(r => r.IfNoneMatch == "*"), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("not implemented", ErrorType.Sender, "NotImplemented", "request", HttpStatusCode.NotImplemented));

        var service = CreateService();

        var uri = await service.UploadFileAsync(new UploadFileRequest("conn", Bucket, [1], "text/plain", "file.txt", "folder", Overwrite: false), TestContext.CancellationToken);

        Assert.AreEqual("https://documents.s3.amazonaws.com/folder/file.txt", uri.AbsoluteUri);
        _client.Verify(c => c.PutObjectAsync(It.Is<PutObjectRequest>(r => r.IfNoneMatch == null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task UploadFileAsync_ReservedCharactersInName_AreEscapedInUri()
    {
        var service = CreateService("http://localhost:9000");

        var uri = await service.UploadFileAsync(new UploadFileRequest("conn", Bucket, [1], "text/plain", "a#b?c%d.txt", "", Overwrite: true), TestContext.CancellationToken);

        Assert.AreEqual("http://localhost:9000/documents/a%23b%3Fc%25d.txt", uri.AbsoluteUri);
        Assert.AreEqual("a#b?c%d.txt", _puts.Single().Key);
    }

    [TestMethod]
    public async Task UploadFileAsync_NonAsciiName_IsUtf8PercentEncoded()
    {
        var service = CreateService();

        var uri = await service.UploadFileAsync(new UploadFileRequest("conn", Bucket, [1], "text/plain", "é.txt", "", Overwrite: true), TestContext.CancellationToken);

        Assert.AreEqual("https://documents.s3.amazonaws.com/%C3%A9.txt", uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task UploadFileAsync_OrdinaryName_UriIsUnchanged()
    {
        var aws = CreateService();
        var awsUri = await aws.UploadFileAsync(new UploadFileRequest("conn", Bucket, [1], "text/plain", "file (1).txt", "invoices/2026", Overwrite: true), TestContext.CancellationToken);

        Assert.AreEqual("https://documents.s3.amazonaws.com/invoices/2026/file%20(1).txt", awsUri.AbsoluteUri);

        var compatible = CreateService("http://localhost:9000/");
        var compatibleUri = await compatible.UploadFileAsync(new UploadFileRequest("conn", Bucket, [1], "text/plain", "file.txt", "invoices/2026", Overwrite: true), TestContext.CancellationToken);

        Assert.AreEqual("http://localhost:9000/documents/invoices/2026/file.txt", compatibleUri.AbsoluteUri);
    }

    public TestContext TestContext { get; set; } = null!;

    private S3StorageService CreateService(string? serviceUrl = null)
    {
        var options = new S3StorageOptions
        {
            AccessKey = "fake-access-key",
            SecretKey = "fake-secret-key",
            ServiceUrl = serviceUrl
        };

        return new S3StorageService(OptionsX.Create(options), NullLogger<S3StorageService>.Instance, _client.Object);
    }
}
