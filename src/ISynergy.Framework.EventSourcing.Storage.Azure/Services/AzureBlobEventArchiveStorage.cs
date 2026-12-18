using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using ISynergy.Framework.Core.Validation;
using ISynergy.Framework.EventSourcing.Models;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;
using ISynergy.Framework.EventSourcing.Storage.Azure.Serialization;
using Microsoft.Extensions.Logging;
using System.Text;
using System.Text.Json;

namespace ISynergy.Framework.EventSourcing.Storage.Azure.Services;

/// <summary>
/// Azure Blob Storage implementation of <see cref="IEventArchiveStorage"/>.
/// Events are stored as a JSON array in a tenant-specific container at path
/// <c>{streamType}/{streamId}/{vFrom}-{vTo}.json</c>.
/// Each tenant receives its own isolated container named after the tenant GUID.
/// </summary>
public sealed class AzureBlobEventArchiveStorage : IEventArchiveStorage
{
    private readonly BlobServiceClient _blobServiceClient;
    private readonly ILogger<AzureBlobEventArchiveStorage> _logger;

    /// <summary>Initializes a new instance of <see cref="AzureBlobEventArchiveStorage"/>.</summary>
    /// <param name="blobServiceClient">
    /// Pre-configured <see cref="BlobServiceClient"/>. Register it via Aspire's
    /// <c>AddAzureBlobServiceClient("blobs")</c> (identity-based in published environments,
    /// connection string/emulator locally), or construct it yourself with
    /// <c>new BlobServiceClient(new Uri(serviceUri), credential)</c> for identity-based
    /// authentication. Connection-string clients remain supported as a fallback.
    /// </param>
    /// <param name="logger">Logger.</param>
    public AzureBlobEventArchiveStorage(
        BlobServiceClient blobServiceClient,
        ILogger<AzureBlobEventArchiveStorage> logger)
    {
        Argument.IsNotNull(blobServiceClient);
        Argument.IsNotNull(logger);

        _blobServiceClient = blobServiceClient;
        _logger = logger;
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
        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerNameFor(tenantId));
        await containerClient.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: ct)
            .ConfigureAwait(false);

        // Tenant identity is already encoded in the container name, so the blob path
        // only needs stream coordinates.
        var blobPath = $"{streamType}/{streamId}/{versionFrom}-{versionTo}.json";
        var blobClient = containerClient.GetBlobClient(blobPath);

        var json = JsonSerializer.Serialize(events, EventArchiveJsonContext.Default.IReadOnlyListEventRecord);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        await blobClient.UploadAsync(stream, overwrite: true, cancellationToken: ct)
            .ConfigureAwait(false);

        _logger.LogDebug(
            "Uploaded {Count} events to blob {Container}/{Path}",
            events.Count, ContainerNameFor(tenantId), blobPath);

        return blobPath;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EventRecord>> DownloadEventsAsync(
        Guid tenantId,
        string storagePath,
        CancellationToken ct = default)
    {
        ValidateStoragePath(storagePath);

        var containerClient = _blobServiceClient.GetBlobContainerClient(ContainerNameFor(tenantId));
        var blobClient = containerClient.GetBlobClient(storagePath);

        var response = await blobClient.DownloadContentAsync(ct).ConfigureAwait(false);
        var json = response.Value.Content.ToString();

        var events = JsonSerializer.Deserialize(json, EventArchiveJsonContext.Default.ListEventRecord);
        return events ?? [];
    }

    /// <summary>
    /// Returns the blob container name for the given tenant.
    /// The tenant GUID (lowercase) is used directly as the container name,
    /// giving each tenant a fully isolated storage container.
    /// </summary>
    private static string ContainerNameFor(Guid tenantId) => tenantId.ToString("D").ToLowerInvariant();

    /// <summary>Longest blob name Azure Blob Storage accepts.</summary>
    private const int MaxStoragePathLength = 1024;

    /// <summary>
    /// Rejects a storage path that could address anything other than a blob inside the tenant container:
    /// empty or oversized values, a leading slash, empty, <c>.</c> or <c>..</c> segments, backslashes, a scheme or
    /// drive colon, query or fragment markers, and control characters.
    /// </summary>
    /// <exception cref="ArgumentException">The storage path is not a plain relative blob path.</exception>
    private static void ValidateStoragePath(string storagePath)
    {
        if (string.IsNullOrWhiteSpace(storagePath))
            throw new ArgumentException("Storage path must not be empty.", nameof(storagePath));

        if (storagePath.Length > MaxStoragePathLength)
            throw new ArgumentException($"Storage path must not exceed {MaxStoragePathLength} characters.", nameof(storagePath));

        foreach (var c in storagePath)
        {
            if (char.IsControl(c) || c is '\\' or ':' or '?' or '#')
                throw new ArgumentException("Storage path contains a character that is not allowed in an archive path.", nameof(storagePath));
        }

        if (storagePath.StartsWith('/'))
            throw new ArgumentException("Storage path must be relative and must not start with '/'.", nameof(storagePath));

        foreach (var segment in storagePath.Split('/'))
        {
            if (segment.Length == 0 || segment is "." or "..")
                throw new ArgumentException("Storage path must not contain empty, '.' or '..' segments.", nameof(storagePath));
        }
    }
}
