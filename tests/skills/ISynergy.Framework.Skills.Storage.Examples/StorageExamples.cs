#region storage.usings
using Azure;
using Azure.Identity;
using ISynergy.Framework.Storage.Abstractions.Models;
using ISynergy.Framework.Storage.Abstractions.Services;
using ISynergy.Framework.Storage.Azure.Extensions;
using ISynergy.Framework.Storage.S3.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
#endregion

namespace ISynergy.Framework.Skills.Storage.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-storage/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class StorageExamples
{
    private const string DefaultConnection = "default";
    private const string DocumentsContainer = "documents";
    private const string InvoiceFileName = "invoice-1001.pdf";
    private const string InvoicesFolder = "invoices/2026";

    public static void RegisterAzure(IServiceCollection services, IConfiguration configuration)
    {
#region storage.azure.registration
        services.AddAzureStorageIntegration(configuration);
#endregion
    }

    public static void RegisterAzureWithCredential(IServiceCollection services, IConfiguration configuration)
    {
#region storage.azure.credential
        services.AddAzureStorageIntegration(configuration, credential: new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
#endregion
    }

    public static void RegisterS3(IServiceCollection services, IConfiguration configuration)
    {
#region storage.s3.registration
        services.AddS3StorageIntegration(configuration);
#endregion
    }

    public static async Task UploadAsync(IStorageService storage, byte[] bytes, CancellationToken cancellationToken)
    {
#region storage.upload
        await storage.UploadFileAsync(new UploadFileRequest(
            ConnectionStringName: DefaultConnection,
            ContainerName: DocumentsContainer,
            FileBytes: bytes,
            ContentType: "application/pdf",
            Filename: InvoiceFileName,
            Folder: InvoicesFolder), cancellationToken);
#endregion
    }

    public static async Task UploadErrorsAsync(IStorageService storage, byte[] bytes, CancellationToken cancellationToken)
    {
#region storage.upload-errors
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
#endregion
    }

    public static async Task OperationsAsync(IStorageService storage, byte[] bytes, CancellationToken cancellationToken)
    {
#region storage.operations
        await storage.DownloadFileAsync(DefaultConnection, DocumentsContainer, InvoiceFileName, InvoicesFolder, cancellationToken);
        await storage.UpdateFileAsync(DefaultConnection, DocumentsContainer, bytes, "application/pdf", InvoiceFileName, InvoicesFolder, cancellationToken);
        await storage.RemoveFileAsync(DefaultConnection, DocumentsContainer, InvoiceFileName, InvoicesFolder, cancellationToken);
#endregion
    }
}
