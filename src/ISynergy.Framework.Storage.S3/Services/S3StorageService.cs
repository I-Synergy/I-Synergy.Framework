using System.Net;
using System.Text;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.Storage.Abstractions.Models;
using ISynergy.Framework.Storage.Abstractions.Services;
using ISynergy.Framework.Storage.S3.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.Storage.S3.Services;

/// <summary>
/// Storage service implementation for AWS S3 and S3-compatible providers (MinIO, etc.).
/// Implements <see cref="IStorageService" />.
/// </summary>
/// <seealso cref="IStorageService" />
internal class S3StorageService : IStorageService, IDisposable
{
    private readonly ILogger<S3StorageService> _logger;
    private readonly IAmazonS3 _client;
    private readonly S3StorageOptions _options;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="S3StorageService"/> class.
    /// </summary>
    /// <param name="options">The S3 storage options.</param>
    /// <param name="logger">The logger.</param>
    public S3StorageService(
        IOptions<S3StorageOptions> options,
        ILogger<S3StorageService> logger)
        : this(options, logger, client: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="S3StorageService"/> class with an optional
    /// client. Tests supply a fake client; without one, an <see cref="AmazonS3Client"/> is created
    /// from the options. The service owns the client and disposes it.
    /// </summary>
    /// <param name="options">The S3 storage options.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="client">An optional client to use instead of one created from the options.</param>
    internal S3StorageService(
        IOptions<S3StorageOptions> options,
        ILogger<S3StorageService> logger,
        IAmazonS3? client)
    {
        Argument.IsNotNull(options);
        Argument.IsNotNull(logger);

        _options = options.Value;

        Argument.IsNotNullOrEmpty(_options.AccessKey);
        Argument.IsNotNullOrEmpty(_options.SecretKey);

        _logger = logger;
        _client = client ?? CreateClient(_options);
    }

    /// <summary>
    /// Upload file as an asynchronous operation.
    /// </summary>
    /// <param name="request">The upload parameters, see <see cref="UploadFileRequest"/>. The connection string name is not used for S3; credentials are configured via <see cref="S3StorageOptions"/>.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The URI of the uploaded object.</returns>
    /// <remarks>
    /// With <see cref="UploadFileRequest.Overwrite"/> set to <c>false</c> the object is checked first, so a
    /// server that ignores <c>If-None-Match</c> still refuses to overwrite. The write itself is conditional
    /// (<c>If-None-Match: *</c>), which closes the race between the check and the write on servers that
    /// enforce it. A server that rejects the header with <c>501 Not Implemented</c> gets the check only, so a
    /// concurrent upload of the same key can still overwrite there.
    /// </remarks>
    /// <exception cref="IOException">Thrown when <see cref="UploadFileRequest.Overwrite"/> is <c>false</c> and the object already exists.</exception>
    public async Task<Uri> UploadFileAsync(UploadFileRequest request, CancellationToken cancellationToken = default)
    {
        Argument.IsNotNull(request);

        var (_, containerName, fileBytes, contentType, filename, folder, overwrite) = request;

        Argument.IsNotNullOrEmpty(containerName);
        Argument.IsNotNullOrEmpty(filename);
        Argument.IsNotNull(fileBytes);

        var key = GetObjectKey(folder, filename);

        if (overwrite)
        {
            await _client.PutObjectAsync(CreatePutRequest(containerName, key, fileBytes, contentType), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            if (await ObjectExistsAsync(containerName, key, cancellationToken).ConfigureAwait(false))
                throw CreateExistsException(containerName, key);

            var conditionalRequest = CreatePutRequest(containerName, key, fileBytes, contentType);
            conditionalRequest.IfNoneMatch = "*";

            try
            {
                await _client.PutObjectAsync(conditionalRequest, cancellationToken).ConfigureAwait(false);
            }
            catch (AmazonS3Exception exception) when (IsConditionalWriteConflict(exception))
            {
                throw CreateExistsException(containerName, key);
            }
            catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotImplemented)
            {
                _logger.LogWarning(
                    exception,
                    "Bucket {Bucket} does not support conditional writes; {Key} was checked but the write is not conditional",
                    containerName,
                    key);

                await _client.PutObjectAsync(CreatePutRequest(containerName, key, fileBytes, contentType), cancellationToken).ConfigureAwait(false);
            }
        }

        _logger.LogInformation("Uploaded object {Key} to bucket {Bucket}", key, containerName);

        return BuildObjectUri(containerName, key);
    }

    /// <summary>
    /// Download file as an asynchronous operation.
    /// </summary>
    /// <param name="connectionStringName">Not used for S3; credentials are configured via <see cref="S3StorageOptions"/>.</param>
    /// <param name="containerName">The S3 bucket name.</param>
    /// <param name="filename">The file name.</param>
    /// <param name="folder">The folder prefix within the bucket.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The file content as a byte array.</returns>
    public async Task<byte[]> DownloadFileAsync(
        string connectionStringName,
        string containerName,
        string filename,
        string folder,
        CancellationToken cancellationToken = default)
    {
        Argument.IsNotNullOrEmpty(containerName);
        Argument.IsNotNullOrEmpty(filename);

        var key = GetObjectKey(folder, filename);

        var request = new GetObjectRequest
        {
            BucketName = containerName,
            Key = key
        };

        using var response = await _client.GetObjectAsync(request, cancellationToken).ConfigureAwait(false);
        using var stream = new MemoryStream();

        await response.ResponseStream.CopyToAsync(stream, cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Downloaded object {Key} from bucket {Bucket}", key, containerName);

        return stream.ToArray();
    }

    /// <summary>
    /// Update file as an asynchronous operation.
    /// </summary>
    /// <param name="connectionStringName">Not used for S3; credentials are configured via <see cref="S3StorageOptions"/>.</param>
    /// <param name="containerName">The S3 bucket name.</param>
    /// <param name="fileBytes">The updated file content.</param>
    /// <param name="contentType">The MIME content type.</param>
    /// <param name="filename">The file name.</param>
    /// <param name="folder">The folder prefix within the bucket.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The URI of the updated object.</returns>
    public async Task<Uri> UpdateFileAsync(
        string connectionStringName,
        string containerName,
        byte[] fileBytes,
        string contentType,
        string filename,
        string folder,
        CancellationToken cancellationToken = default)
    {
        Argument.IsNotNullOrEmpty(containerName);
        Argument.IsNotNullOrEmpty(filename);
        Argument.IsNotNull(fileBytes);

        var key = GetObjectKey(folder, filename);

        await _client.PutObjectAsync(CreatePutRequest(containerName, key, fileBytes, contentType), cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Updated object {Key} in bucket {Bucket}", key, containerName);

        return BuildObjectUri(containerName, key);
    }

    /// <summary>
    /// Remove file as an asynchronous operation.
    /// </summary>
    /// <param name="connectionStringName">Not used for S3; credentials are configured via <see cref="S3StorageOptions"/>.</param>
    /// <param name="containerName">The S3 bucket name.</param>
    /// <param name="filename">The file name.</param>
    /// <param name="folder">The folder prefix within the bucket.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> if the object was deleted; <c>false</c> if it did not exist.</returns>
    public async Task<bool> RemoveFileAsync(
        string connectionStringName,
        string containerName,
        string filename,
        string folder,
        CancellationToken cancellationToken = default)
    {
        Argument.IsNotNullOrEmpty(containerName);
        Argument.IsNotNullOrEmpty(filename);

        var key = GetObjectKey(folder, filename);

        return await DeleteObjectIfExistsAsync(containerName, key, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                _client.Dispose();
            }

            _disposed = true;
        }
    }

    private static AmazonS3Client CreateClient(S3StorageOptions options)
    {
        var credentials = new BasicAWSCredentials(options.AccessKey, options.SecretKey);
        var config = new AmazonS3Config
        {
            ForcePathStyle = options.ForcePathStyle
        };

        if (!string.IsNullOrEmpty(options.ServiceUrl))
        {
            config.ServiceURL = options.ServiceUrl;
        }
        else
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(options.Region);
        }

        return new AmazonS3Client(credentials, config);
    }

    private static PutObjectRequest CreatePutRequest(string bucketName, string key, byte[] fileBytes, string contentType)
    {
        return new PutObjectRequest
        {
            BucketName = bucketName,
            Key = key,
            InputStream = new MemoryStream(fileBytes),
            ContentType = contentType,
            AutoCloseStream = true
        };
    }

    private static bool IsConditionalWriteConflict(AmazonS3Exception exception)
    {
        // 412: the object exists. 409 ConditionalRequestConflict: a concurrent write to the same key.
        return exception.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict;
    }

    private static IOException CreateExistsException(string bucketName, string key)
    {
        return new IOException($"Object '{key}' already exists in bucket '{bucketName}'. Use overwrite=true to replace it.");
    }

    private static string GetObjectKey(string folder, string filename)
    {
        var key = string.IsNullOrEmpty(folder)
            ? filename
            : $"{folder.TrimEnd('/')}/{filename}";

        // Normalize separators and drop '.'/'..' segments so a crafted folder or filename cannot
        // escape the intended key space (path traversal within the bucket).
        var segments = key
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(segment => segment is not "." and not "..");

        return string.Join('/', segments);
    }

    /// <summary>
    /// Builds the object URL. The key is escaped segment by segment, so '#', '?' and '%' in a name are
    /// part of the path. Characters that are legal in a path segment are left as they are, so ordinary
    /// names produce the same URL as before.
    /// </summary>
    private Uri BuildObjectUri(string bucketName, string key)
    {
        var encodedKey = string.Join('/', key.Split('/').Select(EscapePathSegment));
        var serviceUrl = _options.ServiceUrl;

        return string.IsNullOrEmpty(serviceUrl)
            ? new Uri($"https://{bucketName}.s3.amazonaws.com/{encodedKey}")
            : new Uri($"{serviceUrl.TrimEnd('/')}/{EscapePathSegment(bucketName)}/{encodedKey}");
    }

    private static string EscapePathSegment(string segment)
    {
        var builder = new StringBuilder(segment.Length);

        foreach (var value in Encoding.UTF8.GetBytes(segment))
        {
            if (value < 0x80 && IsPathSegmentCharacter((char)value))
                builder.Append((char)value);
            else
                builder.Append('%').Append(value.ToString("X2"));
        }

        return builder.ToString();
    }

    private static bool IsPathSegmentCharacter(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character is '-' or '.' or '_' or '~'
            or '!' or '$' or '&' or '\'' or '(' or ')' or '*' or '+' or ',' or ';' or '=' or ':' or '@';
    }

    private async Task<bool> ObjectExistsAsync(string bucketName, string key, CancellationToken cancellationToken)
    {
        try
        {
            await _client.GetObjectMetadataAsync(bucketName, key, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    private async Task<bool> DeleteObjectIfExistsAsync(string bucketName, string key, CancellationToken cancellationToken)
    {
        if (!await ObjectExistsAsync(bucketName, key, cancellationToken).ConfigureAwait(false))
            return false;

        var request = new DeleteObjectRequest { BucketName = bucketName, Key = key };
        await _client.DeleteObjectAsync(request, cancellationToken).ConfigureAwait(false);
        return true;
    }
}
