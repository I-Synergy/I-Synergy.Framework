#region key-vault.usings
using Azure.Identity;
using ISynergy.Framework.KeyVault.Abstractions.Services;
using ISynergy.Framework.KeyVault.Azure.Extensions;
using ISynergy.Framework.KeyVault.OpenBao.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
#endregion

namespace ISynergy.Framework.Skills.KeyVault.Examples;

/// <summary>
/// Compiled source of the C# blocks in skills/isynergy-framework-key-vault/SKILL.md. Each region is copied verbatim
/// into the skill; scripts/check-consumer-skills.py fails when the two differ.
/// </summary>
internal static class KeyVaultExamples
{
    private const string SecretMountPoint = "secret";

    public static void RegisterAzure(IServiceCollection services, string vaultUri)
    {
#region key-vault.azure.registration
        services.AddAzureKeyVaultIntegration(vaultUri);
#endregion
    }

    public static void RegisterAzureWithCredential(IServiceCollection services, string vaultUri)
    {
#region key-vault.azure.credential
        services.AddAzureKeyVaultIntegration(
            vaultUri,
            new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
#endregion
    }

    public static void RegisterOpenBao(IServiceCollection services, IConfiguration configuration)
    {
#region key-vault.openbao.registration
        services.AddOpenBaoKeyVaultIntegration(configuration);
#endregion
    }

    public static void PersistDataProtectionKeys(IServiceCollection services, string openBaoUri, string vaultToken)
    {
#region key-vault.dataprotection
        services.AddDataProtection()
            .PersistKeysToOpenBao(openBaoUri, vaultToken, keyPath: "isynergy/dataprotection", mountPoint: SecretMountPoint);
#endregion
    }

    public static async Task OperationsAsync(IKeyVaultService keyVault, string password, CancellationToken cancellationToken)
    {
#region key-vault.operations
        await keyVault.GetSecretAsync("app/smtp", SecretMountPoint, cancellationToken);
        await keyVault.SetSecretAsync("app/smtp", new Dictionary<string, object> { ["password"] = password }, SecretMountPoint, cancellationToken);
        await keyVault.ListPathsAsync("app", SecretMountPoint, cancellationToken);
#endregion
    }
}
