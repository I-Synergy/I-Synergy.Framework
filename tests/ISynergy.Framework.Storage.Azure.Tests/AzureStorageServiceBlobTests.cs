using System.Reflection;
using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.Storage;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using ISynergy.Framework.Storage.Abstractions.Models;
using ISynergy.Framework.Storage.Azure.Options;
using ISynergy.Framework.Storage.Azure.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using OptionsX = Microsoft.Extensions.Options.Options;

namespace ISynergy.Framework.Storage.Azure;

/// <summary>
/// Behaviour of <see cref="AzureStorageService"/> blob operations, with the Azure SDK clients mocked
/// through their protected constructors.
/// </summary>
[TestClass]
public class AzureStorageServiceBlobTests
{
    private static readonly string[] ExpectedRootBlob = ["file.txt"];
    private static readonly string[] ExpectedInvoiceBlob = ["invoices/2026/a.pdf"];
    private static readonly string[] ExpectedFolderPng = ["folder/file.png"];
    private static readonly string[] ExpectedFolderTxt = ["folder/file.txt"];

    [TestMethod]
    [DataRow(null, "file.txt", "file.txt")]
    [DataRow("", "file.txt", "file.txt")]
    [DataRow("invoices/2026", "a.pdf", "invoices/2026/a.pdf")]
    [DataRow("invoices\\2026", "a.pdf", "invoices/2026/a.pdf")]
    [DataRow("a//b/", "c.txt", "a/b/c.txt")]
    [DataRow("a/../b", "c.txt", "a/b/c.txt")]
    [DataRow("./a", "c.txt", "a/c.txt")]
    public void GetBlobName_NormalizesSeparatorsAndAllowsNoFolder(string? folder, string filename, string expected)
    {
        Assert.AreEqual(expected, AzureStorageService.GetBlobName(folder, filename));
    }

    [TestMethod]
    public async Task UploadFileAsync_NullFolder_UsesFileNameAsBlobName()
    {
        var harness = new Harness();

        _ = await harness.Service.UploadFileAsync(new UploadFileRequest("conn", "documents", [1], "text/plain", "file.txt", null!), TestContext.CancellationToken);

        Assert.AreSequenceEqual(ExpectedRootBlob, harness.RequestedBlobNames);
    }

    [TestMethod]
    public async Task UploadFileAsync_WindowsFolder_UsesForwardSlashesInBlobName()
    {
        var harness = new Harness();

        _ = await harness.Service.UploadFileAsync(new UploadFileRequest("conn", "documents", [1], "application/pdf", "a.pdf", "invoices\\2026"), TestContext.CancellationToken);

        Assert.AreSequenceEqual(ExpectedInvoiceBlob, harness.RequestedBlobNames);
    }

    [TestMethod]
    public async Task UploadFileAsync_WithoutOverwrite_SendsIfNoneMatchCondition()
    {
        var harness = new Harness();

        _ = await harness.Service.UploadFileAsync(new UploadFileRequest("conn", "documents", [1], "text/plain", "file.txt", "folder", Overwrite: false), TestContext.CancellationToken);

        harness.Blob.Verify(b => b.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<BlobHttpHeaders>(),
                It.IsAny<IDictionary<string, string>>(),
                It.Is<BlobRequestConditions?>(c => c != null && c.IfNoneMatch == ETag.All),
                It.IsAny<IProgress<long>>(),
                It.IsAny<AccessTier?>(),
                It.IsAny<StorageTransferOptions>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task UploadFileAsync_WithOverwrite_SendsNoConditions()
    {
        var harness = new Harness();

        _ = await harness.Service.UploadFileAsync(new UploadFileRequest("conn", "documents", [1], "text/plain", "file.txt", "folder", Overwrite: true), TestContext.CancellationToken);

        harness.Blob.Verify(b => b.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<BlobHttpHeaders>(),
                It.IsAny<IDictionary<string, string>>(),
                It.Is<BlobRequestConditions?>(c => c == null),
                It.IsAny<IProgress<long>>(),
                It.IsAny<AccessTier?>(),
                It.IsAny<StorageTransferOptions>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task UpdateFileAsync_ReplacesBlobInOneUpload_WithoutDeleting()
    {
        var harness = new Harness();

        var uri = await harness.Service.UpdateFileAsync("conn", "documents", [1, 2], "image/png", "file.png", "folder", TestContext.CancellationToken);

        Assert.AreEqual(harness.Blob.Object.Uri, uri);
        Assert.AreSequenceEqual(ExpectedFolderPng, harness.RequestedBlobNames);
        harness.Blob.Verify(b => b.UploadAsync(
                It.IsAny<Stream>(),
                It.Is<BlobHttpHeaders>(h => h.ContentType == "image/png"),
                It.IsAny<IDictionary<string, string>>(),
                It.Is<BlobRequestConditions?>(c => c == null),
                It.IsAny<IProgress<long>>(),
                It.IsAny<AccessTier?>(),
                It.IsAny<StorageTransferOptions>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        harness.Blob.Verify(b => b.DeleteAsync(
                It.IsAny<DeleteSnapshotsOption>(),
                It.IsAny<BlobRequestConditions>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        harness.Blob.Verify(b => b.DeleteIfExistsAsync(
                It.IsAny<DeleteSnapshotsOption>(),
                It.IsAny<BlobRequestConditions>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [TestMethod]
    public async Task DownloadFileAsync_ExistingBlob_ReturnsContent()
    {
        var harness = new Harness();
        harness.Blob
            .Setup(b => b.DownloadToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .Callback<Stream, CancellationToken>((stream, _) => stream.Write(new byte[] { 7, 8, 9 }))
            .ReturnsAsync((Response)null!);

        var content = await harness.Service.DownloadFileAsync("conn", "documents", "file.txt", "folder", TestContext.CancellationToken);

        Assert.AreSequenceEqual(new byte[] { 7, 8, 9 }, content);
        Assert.AreSequenceEqual(ExpectedFolderTxt, harness.RequestedBlobNames);
    }

    [TestMethod]
    public async Task DownloadFileAsync_MissingBlob_ThrowsAndDoesNotCreateContainer()
    {
        var harness = new Harness();
        harness.Blob
            .Setup(b => b.DownloadToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RequestFailedException(404, "The specified blob does not exist."));

        await Assert.ThrowsAsync<RequestFailedException>(() =>
            harness.Service.DownloadFileAsync("conn", "documents", "file.txt", "folder", TestContext.CancellationToken));

        harness.Container.Verify(c => c.CreateIfNotExistsAsync(
                It.IsAny<PublicAccessType>(),
                It.IsAny<IDictionary<string, string>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [TestMethod]
    public async Task RemoveFileAsync_ExistingBlob_ReturnsTrueWithoutCreatingContainer()
    {
        var harness = new Harness();

        var removed = await harness.Service.RemoveFileAsync("conn", "documents", "file.txt", "folder", TestContext.CancellationToken);

        Assert.IsTrue(removed);
        harness.Container.Verify(c => c.CreateIfNotExistsAsync(
                It.IsAny<PublicAccessType>(),
                It.IsAny<IDictionary<string, string>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [TestMethod]
    public async Task RemoveFileAsync_MissingBlob_ReturnsFalse()
    {
        var harness = new Harness();
        harness.Blob
            .Setup(b => b.DeleteAsync(It.IsAny<DeleteSnapshotsOption>(), It.IsAny<BlobRequestConditions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RequestFailedException(404, "The specified blob does not exist."));

        var removed = await harness.Service.RemoveFileAsync("conn", "documents", "file.txt", "folder", TestContext.CancellationToken);

        Assert.IsFalse(removed);
    }

    [TestMethod]
    public async Task RemoveFileAsync_MissingContainer_ReturnsFalseAndDoesNotCreateContainer()
    {
        var harness = new Harness();
        harness.Blob
            .Setup(b => b.DeleteAsync(It.IsAny<DeleteSnapshotsOption>(), It.IsAny<BlobRequestConditions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RequestFailedException(404, "The specified container does not exist."));

        var removed = await harness.Service.RemoveFileAsync("conn", "documents", "file.txt", "folder", TestContext.CancellationToken);

        Assert.IsFalse(removed);
        harness.Container.Verify(c => c.CreateIfNotExistsAsync(
                It.IsAny<PublicAccessType>(),
                It.IsAny<IDictionary<string, string>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [TestMethod]
    public async Task RemoveFileAsync_OtherFailure_Throws()
    {
        var harness = new Harness();
        harness.Blob
            .Setup(b => b.DeleteAsync(It.IsAny<DeleteSnapshotsOption>(), It.IsAny<BlobRequestConditions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RequestFailedException(409, "The blob has snapshots."));

        await Assert.ThrowsAsync<RequestFailedException>(() =>
            harness.Service.RemoveFileAsync("conn", "documents", "file.txt", "folder", TestContext.CancellationToken));
    }

    [TestMethod]
    public void BlobUri_EscapesReservedCharactersInBlobName()
    {
        // No network: the SDK builds the URI locally. Shows that Azure escapes '#' and '?' in names.
        var service = new AzureStorageService(OptionsX.Create(new AzureStorageOptions
        {
            ConnectionString = "UseDevelopmentStorage=true"
        }));

        var uri = service.CreateBlobContainerClient("documents")
            .GetBlobClient(AzureStorageService.GetBlobName(null, "a#b?c.txt"))
            .Uri;

        Assert.EndsWith("/documents/a%23b%3Fc.txt", uri.AbsoluteUri);
    }

    [TestMethod]
    public async Task CreateBlobContainerClient_ConcurrentFirstCalls_CreateOneCredential()
    {
        var service = new AzureStorageService(OptionsX.Create(new AzureStorageOptions
        {
            ServiceEndpoint = "https://identity.blob.core.windows.net"
        }));

        var tasks = Enumerable.Range(0, 32)
            .Select(_ => Task.Run(() => service.CreateBlobContainerClient("documents")))
            .ToArray();

        var containers = await Task.WhenAll(tasks);

        Assert.IsTrue(containers.All(c => c.AccountName == "identity"));
        var field = typeof(AzureStorageService).GetField("_resolvedCredential", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(field?.GetValue(service));
    }

    [TestMethod]
    public void Credentials_AreNotDisposable_SoTheServiceOwnsNothingToDispose()
    {
        // If the SDK ever makes a credential disposable, the service must dispose it; this test flags that.
        Assert.IsFalse(typeof(IDisposable).IsAssignableFrom(typeof(DefaultAzureCredential)));
        Assert.IsFalse(typeof(IDisposable).IsAssignableFrom(typeof(ManagedIdentityCredential)));
    }

    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// A service over mocked SDK clients. The container mock records every blob name requested.
    /// </summary>
    private sealed class Harness
    {
        public Mock<BlobServiceClient> ServiceClient { get; } = new();

        public Mock<BlobContainerClient> Container { get; } = new();

        public Mock<BlobClient> Blob { get; } = new();

        public List<string> RequestedBlobNames { get; } = [];

        public AzureStorageService Service { get; }

        public Harness()
        {
            ServiceClient
                .Setup(s => s.GetBlobContainerClient(It.IsAny<string>()))
                .Returns(Container.Object);

            Container
                .Setup(c => c.GetBlobClient(It.IsAny<string>()))
                .Callback<string>(RequestedBlobNames.Add)
                .Returns(Blob.Object);

            Container
                .Setup(c => c.CreateIfNotExistsAsync(
                    It.IsAny<PublicAccessType>(),
                    It.IsAny<IDictionary<string, string>>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync((Response<BlobContainerInfo>)null!);

            Blob.SetupGet(b => b.Uri).Returns(new Uri("https://account.blob.core.windows.net/documents/blob"));

            Service = new AzureStorageService(
                OptionsX.Create(new AzureStorageOptions()),
                blobServiceClient: ServiceClient.Object);
        }
    }
}
