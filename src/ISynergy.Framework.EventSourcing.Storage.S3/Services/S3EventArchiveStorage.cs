using Amazon.S3;
using Amazon.S3.Model;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.EventSourcing.Models;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;
using ISynergy.Framework.EventSourcing.Storage.S3.Options;
using ISynergy.Framework.EventSourcing.Storage.S3.Serialization;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace ISynergy.Framework.EventSourcing.Storage.S3.Services;

/// <summary>
/// AWS S3 (and S3-compatible) implementation of <see cref="IEventArchiveStorage"/>.
/// Events are stored as a JSON array in a tenant-specific bucket at object key
/// <c>{streamType}/{streamId}/{vFrom}-{vTo}.json</c>.
/// Each tenant receives its own isolated bucket named <c>{bucketNamePrefix}-{tenantId}</c>.
/// </summary>
public sealed class S3EventArchiveStorage : IEventArchiveStorage
{
    private readonly AmazonS3Client _client;
    private readonly string _bucketNamePrefix;
    private readonly ILogger<S3EventArchiveStorage> _logger;
    private readonly string? _expectedBucketOwner;
    private readonly ConcurrentDictionary<string, bool> _ensuredBuckets = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of <see cref="S3EventArchiveStorage"/>.</summary>
    /// <param name="client">
    /// Pre-configured <see cref="AmazonS3Client"/>. Register via
    /// <c>services.AddSingleton(new AmazonS3Client(credentials, config))</c>.
    /// </param>
    /// <param name="bucketNamePrefix">
    /// A short, lowercase prefix prepended to every per-tenant bucket name
    /// (e.g. <c>"myapp"</c> → bucket <c>myapp-{tenantId}</c>).
    /// Must be lowercase, contain only letters, digits, and hyphens, and leave
    /// room for the trailing <c>-{36-char-guid}</c> within the 63-character S3 limit.
    /// </param>
    /// <param name="logger">Logger.</param>
    public S3EventArchiveStorage(
        AmazonS3Client client,
        string bucketNamePrefix,
        ILogger<S3EventArchiveStorage> logger)
        : this(client, bucketNamePrefix, logger, new S3EventArchiveStorageOptions())
    {
    }

    /// <summary>Initializes a new instance of <see cref="S3EventArchiveStorage"/> with options.</summary>
    /// <param name="client">Pre-configured <see cref="AmazonS3Client"/>.</param>
    /// <param name="bucketNamePrefix">The prefix of every per-tenant bucket name.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="options">The storage options.</param>
    public S3EventArchiveStorage(
        AmazonS3Client client,
        string bucketNamePrefix,
        ILogger<S3EventArchiveStorage> logger,
        S3EventArchiveStorageOptions options)
    {
        Argument.IsNotNull(options);
        Argument.IsNotNull(client);
        Argument.IsNotNullOrEmpty(bucketNamePrefix);
        Argument.IsNotNull(logger);

        _client = client;
        _bucketNamePrefix = bucketNamePrefix;
        _logger = logger;
        _expectedBucketOwner = options.ExpectedBucketOwner;
    }

    /// <inheritdoc />
    public async Task<string> UploadEventsAsync(
        Guid tenantId,
        string streamType,
        Guid streamId,
        long versionFrom,
        long versionTo,
        IReadOnlyList<EventRecord> events,
        CancellationToken ct = default)
    {
        var bucketName = BucketNameFor(tenantId);
        await EnsureBucketExistsAsync(bucketName, ct).ConfigureAwait(false);

        // Tenant identity is already encoded in the bucket name, so the object key
        // only needs stream coordinates.
        var key = $"{streamType}/{streamId}/{versionFrom}-{versionTo}.json";
        var json = JsonSerializer.Serialize(events, EventArchiveJsonContext.Default.IReadOnlyListEventRecord);

        var request = new PutObjectRequest
        {
            BucketName = bucketName,
            Key = key,
            InputStream = new MemoryStream(Encoding.UTF8.GetBytes(json)),
            ContentType = "application/json",
            AutoCloseStream = true,
            ExpectedBucketOwner = _expectedBucketOwner
        };

        await _client.PutObjectAsync(request, ct).ConfigureAwait(false);

        _logger.LogDebug(
            "Uploaded {Count} events to S3 {Bucket}/{Key}",
            events.Count, bucketName, key);

        return key;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EventRecord>> DownloadEventsAsync(
        Guid tenantId,
        string storagePath,
        CancellationToken ct = default)
    {
        ValidateStoragePath(storagePath);

        var bucketName = BucketNameFor(tenantId);

        var request = new GetObjectRequest
        {
            BucketName = bucketName,
            Key = storagePath,
            ExpectedBucketOwner = _expectedBucketOwner
        };

        using var response = await _client.GetObjectAsync(request, ct).ConfigureAwait(false);
        using var stream = new MemoryStream();

        await response.ResponseStream.CopyToAsync(stream, ct).ConfigureAwait(false);

        var json = Encoding.UTF8.GetString(stream.ToArray());
        var events = JsonSerializer.Deserialize(json, EventArchiveJsonContext.Default.ListEventRecord);

        _logger.LogDebug(
            "Downloaded {Count} events from S3 {Bucket}/{Key}",
            events?.Count ?? 0, bucketName, storagePath);

        return events ?? [];
    }

    /// <summary>
    /// Returns the S3 bucket name for the given tenant.
    /// The prefix and tenant GUID (lowercase) are combined as <c>{prefix}-{tenantId}</c>,
    /// giving each tenant a fully isolated storage bucket.
    /// </summary>
    private string BucketNameFor(Guid tenantId)
        => $"{_bucketNamePrefix}-{tenantId.ToString("D").ToLowerInvariant()}";

    /// <summary>S3 caps object keys at 1024 bytes; the character count is the stricter bound for ASCII keys.</summary>
    private const int MaxStoragePathLength = 1024;

    /// <summary>
    /// Rejects an object key that could address anything other than an object inside the tenant bucket:
    /// empty or oversized values, a leading slash, empty, <c>.</c> or <c>..</c> segments, backslashes, a scheme or
    /// drive colon, query or fragment markers, and control characters.
    /// </summary>
    /// <exception cref="ArgumentException">The storage path is not a plain relative object key.</exception>
    private static void ValidateStoragePath(string storagePath)
    {
        if (string.IsNullOrWhiteSpace(storagePath))
            throw new ArgumentException("Storage path must not be empty.", nameof(storagePath));

        if (storagePath.Length > MaxStoragePathLength)
            throw new ArgumentException($"Storage path must not exceed {MaxStoragePathLength} characters.", nameof(storagePath));

        if (storagePath.Any(c => char.IsControl(c) || c is '\\' or ':' or '?' or '#'))
            throw new ArgumentException("Storage path contains a character that is not allowed in an archive path.", nameof(storagePath));

        if (storagePath.StartsWith('/'))
            throw new ArgumentException("Storage path must be relative and must not start with '/'.", nameof(storagePath));

        if (storagePath.Split('/').Any(segment => segment.Length == 0 || segment is "." or ".."))
            throw new ArgumentException("Storage path must not contain empty, '.' or '..' segments.", nameof(storagePath));
    }

    private async Task EnsureBucketExistsAsync(string bucketName, CancellationToken ct)
    {
        // Each bucket is requested once per storage instance; later uploads skip the round trip.
        if (_ensuredBuckets.ContainsKey(bucketName))
            return;

        try
        {
            await _client.PutBucketAsync(
                new PutBucketRequest { BucketName = bucketName, UseClientRegion = true },
                ct).ConfigureAwait(false);
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode is "BucketAlreadyOwnedByYou")
        {
            // Bucket already exists and belongs to this account — safe to continue.
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode is "AccessDenied")
        {
            // The credentials may not create buckets, so the bucket is expected to be provisioned. A missing
            // bucket still fails the PutObject call that follows.
            _logger.LogDebug(ex, "Bucket {Bucket} could not be created by these credentials; assuming it is provisioned.", bucketName);
        }

        _ensuredBuckets.TryAdd(bucketName, true);
    }
}
