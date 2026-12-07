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
    public static void RegisterAzure(IServiceCollection services)
    {
#region key-vault.azure.registration
        services.AddAzureKeyVaultIntegration("https://contoso-vault.vault.azure.net/");
#endregion
    }

    public static void RegisterAzureWithCredential(IServiceCollection services)
    {
#region key-vault.azure.credential
        services.AddAzureKeyVaultIntegration(
            "https://contoso-vault.vault.azure.net/",
            new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
#endregion
    }

    public static void RegisterOpenBao(IServiceCollection services, IConfiguration configuration)
    {
#region key-vault.openbao.registration
        services.AddOpenBaoKeyVaultIntegration(configuration);
#endregion
    }

    public static void PersistDataProtectionKeys(IServiceCollection services, string vaultToken)
    {
#region key-vault.dataprotection
        services.AddDataProtection()
            .PersistKeysToOpenBao("https://openbao.example.com:8200", vaultToken, keyPath: "isynergy/dataprotection", mountPoint: "secret");
#endregion
    }

    public static async Task OperationsAsync(IKeyVaultService keyVault, string password, CancellationToken cancellationToken)
    {
#region key-vault.operations
        IDictionary<string, string?> secret = await keyVault.GetSecretAsync("app/smtp", "secret", cancellationToken);
        await keyVault.SetSecretAsync("app/smtp", new Dictionary<string, object> { ["password"] = password }, "secret", cancellationToken);
        IReadOnlyList<string> paths = await keyVault.ListPathsAsync("app", "secret", cancellationToken);
#endregion
    }
}
