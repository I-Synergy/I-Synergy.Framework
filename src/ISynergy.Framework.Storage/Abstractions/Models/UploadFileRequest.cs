namespace ISynergy.Framework.Storage.Abstractions.Models;

/// <summary>
/// Parameters for uploading a file to a storage container.
/// </summary>
/// <param name="ConnectionStringName">The connection string name used to resolve the storage account. Ignored by implementations that configure credentials elsewhere (S3).</param>
/// <param name="ContainerName">The container (Azure) or bucket (S3) name.</param>
/// <param name="FileBytes">The file content.</param>
/// <param name="ContentType">The MIME content type.</param>
/// <param name="Filename">The file name.</param>
/// <param name="Folder">The folder or key prefix within the container.</param>
/// <param name="Overwrite">If <c>true</c>, an existing file with the same name is replaced; otherwise the upload fails.</param>
public sealed record UploadFileRequest(
    string ConnectionStringName,
    string ContainerName,
    byte[] FileBytes,
    string ContentType,
    string Filename,
    string Folder,
    bool Overwrite = false);
