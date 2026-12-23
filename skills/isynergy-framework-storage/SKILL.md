---
name: isynergy-framework-storage
description: "I-Synergy Framework: Use when a project stores, downloads, replaces or deletes files through ISynergy.Framework.Storage with the Azure Blob (ISynergy.Framework.Storage.Azure) or AWS S3 and MinIO (ISynergy.Framework.Storage.S3) provider. Typical requests - register file storage, configure a blob account or bucket, upload or download a file through IStorageService, UploadFileRequest, AddAzureStorageIntegration, AddS3StorageIntegration, storage configuration keys, or storage errors."
---

# Storage

## Packages

- `ISynergy.Framework.Storage`: abstractions only (`IStorageService`, `UploadFileRequest`). It registers nothing.
- `ISynergy.Framework.Storage.Azure`: Azure Blob Storage. Registers `IStorageService`.
- `ISynergy.Framework.Storage.S3`: AWS S3 and S3-compatible servers (MinIO). Registers `IStorageService`.

Install one provider. Targets net10.0 and net11.0.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`, for example `2026.11207.11459`). This skill describes packages built after the `UploadFileRequest` change, where `UploadFileAsync` takes one `UploadFileRequest` and a cancellation token. Older packages take eight positional arguments; check the installed signature first.

The storage fixes listed under "Behavior that surprises" (Azure blob names and update, S3 conditional writes and URI escaping, Azure container creation) are in packages built after those fixes, as noted in the CHANGELOG `Unreleased` section. Older packages keep the earlier behavior: Azure delete-then-upload, S3 check-then-write, unescaped S3 URIs, and `Path.Combine` blob names. Check the installed package's CHANGELOG entry before relying on one of these details.

## Register

Usings for the snippets below:

<!-- example: storage.usings -->
```csharp
using Azure;
using Azure.Identity;
using ISynergy.Framework.Storage.Abstractions.Models;
using ISynergy.Framework.Storage.Abstractions.Services;
using ISynergy.Framework.Storage.Azure.Extensions;
using ISynergy.Framework.Storage.S3.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
```

Azure reads the `AzureStorageOptions` section:

<!-- example: storage.azure.registration -->
```csharp
services.AddAzureStorageIntegration(configuration);
```

```json
{
  "AzureStorageOptions": {
    "AccountName": "mystorageaccount"
  }
}
```

Keys: `ServiceEndpoint`, `AccountName`, `AccountKey`, `ConnectionString`, `ManagedIdentityClientId`, `IncludeQueryInReturnedUri` (default `false`). The first authentication that applies is used:

1. A `BlobServiceClient` already in DI (for example from Aspire). All other keys are ignored.
2. Identity, when `ServiceEndpoint` is set or `AccountName` is set without `AccountKey`. The endpoint is `ServiceEndpoint` or `https://{AccountName}.blob.core.windows.net`. The credential is the one passed to the registration, else a managed identity for `ManagedIdentityClientId`, else `DefaultAzureCredential`.
3. `ConnectionString`, or `AccountName` plus `AccountKey`.

With no usable key, registration succeeds and the first storage call throws `InvalidOperationException`.

<!-- example: storage.azure.credential -->
```csharp
services.AddAzureStorageIntegration(configuration, credential: new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
```

An explicit credential is registered in DI; prefer one for Native AOT, since `DefaultAzureCredential` is not trim-safe.

S3 reads the `S3StorageOptions` section:

<!-- example: storage.s3.registration -->
```csharp
services.AddS3StorageIntegration(configuration);
```

```json
{
  "S3StorageOptions": {
    "ServiceUrl": "http://localhost:9000",
    "AccessKey": "<access key>",
    "SecretKey": "<secret key>",
    "Region": "us-east-1",
    "ForcePathStyle": true
  }
}
```

- `ServiceUrl`: leave empty for AWS (the endpoint comes from `Region`); set it for MinIO.
- `AccessKey` and `SecretKey` are required. Their absence is an error when `IStorageService` is first resolved, not at registration.
- `Region` defaults to `us-east-1`. `ForcePathStyle` defaults to `false`; use `true` for MinIO. Only static keys are supported. IAM roles and instance profiles are not used, so a long-lived key is always required.

## Operations

Every method takes a `connectionStringName`. Azure rejects an empty value and both providers ignore it; pass a non-empty name such as `"default"`.

- `UploadFileAsync(UploadFileRequest request, CancellationToken)` returns the `Uri` of the blob or object. `Overwrite` defaults to `false`.
- `DownloadFileAsync(connectionStringName, containerName, filename, folder, CancellationToken)` returns the whole file as `byte[]`. Upload and download hold the whole file in memory.
- `UpdateFileAsync(connectionStringName, containerName, fileBytes, contentType, filename, folder, CancellationToken)` returns a `Uri`. It creates the file when missing.
- `RemoveFileAsync(connectionStringName, containerName, filename, folder, CancellationToken)` returns `true` when a file was deleted and `false` when it did not exist.

<!-- example: storage.upload -->
```csharp
await storage.UploadFileAsync(new UploadFileRequest(
    ConnectionStringName: DefaultConnection,
    ContainerName: DocumentsContainer,
    FileBytes: bytes,
    ContentType: "application/pdf",
    Filename: InvoiceFileName,
    Folder: InvoicesFolder), cancellationToken);
```

<!-- example: storage.upload-errors -->
```csharp
try
{
    await storage.UploadFileAsync(new UploadFileRequest(DefaultConnection, DocumentsContainer, bytes, "application/pdf", InvoiceFileName, InvoicesFolder), cancellationToken);
}
catch (IOException)
{
    // S3: the object already exists and Overwrite is false.
}
catch (RequestFailedException)
{
    // Azure: the blob already exists and Overwrite is false.
}
```

<!-- example: storage.operations -->
```csharp
await storage.DownloadFileAsync(DefaultConnection, DocumentsContainer, InvoiceFileName, InvoicesFolder, cancellationToken);
await storage.UpdateFileAsync(DefaultConnection, DocumentsContainer, bytes, "application/pdf", InvoiceFileName, InvoicesFolder, cancellationToken);
await storage.RemoveFileAsync(DefaultConnection, DocumentsContainer, InvoiceFileName, InvoicesFolder, cancellationToken);
```

## Behavior that surprises

- A download of a missing file throws (`RequestFailedException` on Azure, `AmazonS3Exception` on S3). It never returns `null` or an empty array. Only `RemoveFileAsync` reports absence, by returning `false`.
- A second upload of the same name throws, because `Overwrite` defaults to `false`. Azure enforces this with a conditional write (`If-None-Match: *`). S3 checks that the object is missing, then sends a conditional write (`If-None-Match: *`); the conflict is an `IOException`. On a server that enforces `If-None-Match`, a concurrent upload of the same key cannot overwrite. A server that ignores the header is still refused by the check, but two concurrent uploads can both pass it there. A server that rejects the header (HTTP 501) gets the check only.
- Azure `UpdateFileAsync` replaces the blob in one overwriting upload. A reader never sees the file missing, and the blob's snapshots are kept. The content type is set on the new blob.
- Containers: Azure creates the container (private access) when an upload or an update runs, so the identity needs permission to create containers. Download and remove never create it, and remove returns `false` when the container is missing. S3 never creates a bucket; uploading to a missing bucket throws.
- Folders are key prefixes. Pass `""` or `null` for the root and no leading slash. Both providers turn `\` into `/` and drop empty, `.` and `..` segments, so pass either separator. Azure Blob Storage treats `\` and `/` as different characters, so a blob that an earlier version wrote with `\` (on Windows, through `Path.Combine`) has a different name from the one the service now uses. Reads, updates and removes of that file look for the `/` name: `DownloadFileAsync` throws, `RemoveFileAsync` returns `false`, and `UpdateFileAsync` writes a second blob next to the old one. Copy each such blob to its `/` name and delete the old one before relying on the new name.
- Both providers return a `Uri` whose path escapes the name, so `#`, `?` and `%` in a file name are safe.
- Azure returns the `Uri` without a query string. With a shared access signature the query is a credential; set `AzureStorageOptions:IncludeQueryInReturnedUri` to `true` only when callers must receive it (a breaking change: earlier versions always returned it). Without it, the returned `Uri` alone does not grant access to a private blob.
- One registration gives one account; the container or bucket comes from each call. `TryAdd` means a second provider registration is ignored silently, so register one provider only.
- Services read `IOptions<T>`, a snapshot. Configuration changes need a restart.

## Provider differences

| Topic | Azure | S3 |
|---|---|---|
| Container or bucket | Created by upload and update; download and remove never create it | Must exist |
| Empty `connectionStringName` | Rejected | Accepted |
| Config errors | First storage call | First resolution of `IStorageService` |
| Upload conflict | `RequestFailedException`, atomic (`If-None-Match`) | `IOException`; check, then conditional write (`If-None-Match`); the check alone on servers that reject the header |
| Update | One overwriting upload | One write |
| Missing file on remove | `false` | `false` |
| Folder separators | Normalized to `/`; blobs written earlier with `\` have other names | Normalized to `/` |
| Returned `Uri` | Escaped by the SDK | Each path segment escaped |
| Auth | Identity or connection string | Access and secret keys only |
