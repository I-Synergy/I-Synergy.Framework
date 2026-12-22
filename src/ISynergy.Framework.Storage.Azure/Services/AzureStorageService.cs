using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Storage.Abstractions.Models;
using ISynergy.Framework.Storage.Abstractions.Services;
using ISynergy.Framework.Storage.Azure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Storage.Azure.Services;

/// <summary>
/// Class StorageService.
/// Implements the <see cref="IStorageService" />
/// </summary>
/// <remarks>
/// Authentication precedence:
/// an injected <see cref="BlobServiceClient"/> (for example from Aspire) is used first,
/// then identity-based authentication when a service URI is configured, and finally the
/// configured connection string.
/// </remarks>
/// <seealso cref="IStorageService" />
internal class AzureStorageService : IStorageService
{
    private readonly AzureStorageOptions _options;
    private readonly TokenCredential? _credential;
    private readonly BlobServiceClient? _blobServiceClient;
    private readonly Lock _credentialLock = new();

    private TokenCredential? _resolvedCredential;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureStorageService"/> class.
    /// </summary>
    /// <param name="options">The Azure storage options.</param>
    /// <param name="credential">
    /// Optional credential used for identity-based authentication. When omitted, a credential is
    /// created from <see cref="AzureStorageOptions.ManagedIdentityClientId"/>.
    /// </param>
    /// <param name="blobServiceClient">
    /// Optional pre-configured client (for example registered by Aspire). When supplied, it takes
    /// precedence over both identity configuration and the connection string.
    /// </param>
    public AzureStorageService(
        IOptions<AzureStorageOptions> options,
        TokenCredential? credential = null,
        BlobServiceClient? blobServiceClient = null)
    {
        Argument.IsNotNull(options);

        _options = options.Value;
        _credential = credential;
        _blobServiceClient = blobServiceClient;
    }

    /// <summary>
    /// upload file as an asynchronous operation.
    /// </summary>
    /// <param name="request">The upload parameters, see <see cref="UploadFileRequest"/>.</param>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>The blob URI without a query string, unless <see cref="AzureStorageOptions.IncludeQueryInReturnedUri"/> is set.</returns>
    /// <exception cref="RequestFailedException">The blob already exists and <see cref="UploadFileRequest.Overwrite"/> is <c>false</c>.</exception>
    public async Task<Uri> UploadFileAsync(UploadFileRequest request, CancellationToken cancellationToken = default)
    {
        Argument.IsNotNull(request);

        var (connectionStringName, containerName, fileBytes, contentType, filename, folder, overwrite) = request;

        Argument.IsNotNullOrEmpty(connectionStringName);
        Argument.IsNotNullOrEmpty(containerName);

        var blobContainer = CreateBlobContainerClient(containerName);

        _ = await blobContainer
            .CreateIfNotExistsAsync(
                publicAccessType: PublicAccessType.None,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var blobClient = blobContainer.GetBlobClient(GetBlobName(folder, filename));

        await blobClient.UploadAsync(
                new MemoryStream(fileBytes),
                new BlobHttpHeaders
                {
                    ContentType = contentType
                },
                conditions: overwrite ? null : new BlobRequestConditions { IfNoneMatch = new ETag("*") },
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return GetReturnUri(blobClient.Uri);
    }

    /// <summary>
    /// download file as an asynchronous operation.
    /// </summary>
    /// <param name="connectionStringName"></param>
    /// <param name="containerName"></param>
    /// <param name="filename">The filename.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>The file content.</returns>
    /// <exception cref="RequestFailedException">The blob or the container does not exist.</exception>
    public async Task<byte[]> DownloadFileAsync(string connectionStringName, string containerName, string filename, string folder, CancellationToken cancellationToken = default)
    {
        Argument.IsNotNullOrEmpty(connectionStringName);
        Argument.IsNotNullOrEmpty(containerName);

        var blobClient = CreateBlobContainerClient(containerName).GetBlobClient(GetBlobName(folder, filename));

        using var stream = new MemoryStream();

        await blobClient
            .DownloadToAsync(stream, cancellationToken)
            .ConfigureAwait(false);

        return stream.ToArray();
    }

    /// <summary>
    /// update file as an asynchronous operation.
    /// </summary>
    /// <param name="connectionStringName"></param>
    /// <param name="containerName"></param>
    /// <param name="fileBytes">The file stream.</param>
    /// <param name="contentType">Type of the content.</param>
    /// <param name="filename">The filename.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns>The blob URI without a query string, unless <see cref="AzureStorageOptions.IncludeQueryInReturnedUri"/> is set.</returns>
    /// <remarks>
    /// The blob is replaced in one overwriting upload and is created when it does not exist. The
    /// previous blob is not deleted first, so its snapshots are kept.
    /// </remarks>
    public async Task<Uri> UpdateFileAsync(string connectionStringName, string containerName, byte[] fileBytes, string contentType, string filename, string folder, CancellationToken cancellationToken = default)
    {
        Argument.IsNotNullOrEmpty(connectionStringName);
        Argument.IsNotNullOrEmpty(containerName);

        var blobContainer = CreateBlobContainerClient(containerName);

        _ = await blobContainer
            .CreateIfNotExistsAsync(
                publicAccessType: PublicAccessType.None,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var blobClient = blobContainer.GetBlobClient(GetBlobName(folder, filename));

        await blobClient.UploadAsync(
                new MemoryStream(fileBytes),
                new BlobHttpHeaders
                {
                    ContentType = contentType
                },
                conditions: null,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return GetReturnUri(blobClient.Uri);
    }

    /// <summary>
    /// remove file as an asynchronous operation.
    /// </summary>
    /// <param name="connectionStringName"></param>
    /// <param name="containerName"></param>
    /// <param name="filename">The filename.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns><c>true</c> if the blob was deleted; <c>false</c> if the blob or the container did not exist.</returns>
    public async Task<bool> RemoveFileAsync(string connectionStringName, string containerName, string filename, string folder, CancellationToken cancellationToken = default)
    {
        Argument.IsNotNullOrEmpty(connectionStringName);
        Argument.IsNotNullOrEmpty(containerName);

        var blobClient = CreateBlobContainerClient(containerName).GetBlobClient(GetBlobName(folder, filename));

        try
        {
            await blobClient.DeleteAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            // BlobNotFound or ContainerNotFound: nothing to remove.
            return false;
        }
    }

    /// <summary>
    /// Returns the blob address for the caller. The query string is removed, because with a shared access signature it
    /// is a credential; <see cref="AzureStorageOptions.IncludeQueryInReturnedUri"/> keeps it.
    /// </summary>
    private Uri GetReturnUri(Uri blobUri) =>
        _options.IncludeQueryInReturnedUri || string.IsNullOrEmpty(blobUri.Query)
            ? blobUri
            : new Uri(blobUri.GetLeftPart(UriPartial.Path));

    /// <summary>
    /// Creates a container client using the first available authentication mechanism:
    /// injected client, identity endpoint, then connection string.
    /// </summary>
    internal BlobContainerClient CreateBlobContainerClient(string containerName)
    {
        if (_blobServiceClient is not null)
            return _blobServiceClient.GetBlobContainerClient(containerName);

        if (_options.TryGetServiceUri(out var serviceUri))
        {
            var containerUri = new Uri($"{serviceUri.AbsoluteUri.TrimEnd('/')}/{containerName}");
            return new BlobContainerClient(containerUri, GetOrCreateCredential());
        }

        var connectionString = _options.GetEffectiveConnectionString();

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"{nameof(AzureStorageOptions)} is not configured. Set " +
                $"{nameof(AzureStorageOptions)}:{nameof(AzureStorageOptions.ServiceEndpoint)} " +
                $"or {nameof(AzureStorageOptions)}:{nameof(AzureStorageOptions.AccountName)} for " +
                $"identity-based authentication, or " +
                $"{nameof(AzureStorageOptions)}:{nameof(AzureStorageOptions.ConnectionString)} as a fallback.");
        }

        return new BlobContainerClient(connectionString, containerName);
    }

    /// <summary>
    /// Builds the blob name from a folder and a file name. Separators are normalized to '/', and
    /// empty, '.' and '..' segments are dropped, the same normalization as the S3 provider. A null or
    /// empty folder yields the file name alone.
    /// </summary>
    /// <remarks>
    /// Azure Blob Storage treats '\' and '/' as different characters, so a blob written before this
    /// normalization with a '\' separator has a different name than the one this method returns.
    /// </remarks>
    internal static string GetBlobName(string? folder, string filename)
    {
        var name = string.IsNullOrEmpty(folder)
            ? filename
            : $"{folder.TrimEnd('/')}/{filename}";

        var segments = name
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(segment => segment is not "." and not "..");

        return string.Join('/', segments);
    }

    /// <summary>
    /// Returns the configured credential, creating it lazily so the service can be resolved
    /// without acquiring tokens until a storage operation actually runs. Creation is guarded so
    /// concurrent first calls share one credential.
    /// </summary>
    /// <remarks>
    /// <see cref="DefaultAzureCredential"/> probes several credential sources and is not fully
    /// trim/AOT safe. Applications publishing with <c>PublishAot</c> should inject an explicit
    /// <see cref="TokenCredential"/> (for example <see cref="ManagedIdentityCredential"/>) or set
    /// <see cref="AzureStorageOptions.ManagedIdentityClientId"/> to use
    /// <see cref="ManagedIdentityCredential"/>. The credential types do not implement
    /// <see cref="IDisposable"/>, so this service does not own a disposal step.
    /// </remarks>
    private TokenCredential GetOrCreateCredential()
    {
        if (_credential is not null)
            return _credential;

        lock (_credentialLock)
        {
            return _resolvedCredential ??= string.IsNullOrWhiteSpace(_options.ManagedIdentityClientId)
                ? new DefaultAzureCredential()
                : new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(_options.ManagedIdentityClientId));
        }
    }
}
