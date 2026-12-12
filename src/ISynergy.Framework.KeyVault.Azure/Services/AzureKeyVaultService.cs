using System.Text.RegularExpressions;
using Azure;
using Azure.Security.KeyVault.Secrets;
using ISynergy.Framework.KeyVault.Abstractions.Services;

namespace ISynergy.Framework.KeyVault.Azure.Services;

/// <summary>
/// Stores secrets in Azure Key Vault. Key Vault has flat secret names, so each field of a secret is stored as its own
/// secret named <c>{mountPoint}--{path}-{key}</c>, with '/' replaced by '-'. <see cref="GetSecretAsync"/> reads every
/// field stored under that prefix. A secret stored under the name of the path alone (<c>{mountPoint}--{path}</c>) is
/// still read, and is returned under the key <c>value</c>, for data written by earlier versions.
/// </summary>
internal sealed partial class AzureKeyVaultService(SecretClient secretClient) : IKeyVaultService
{
    /// <summary>
    /// Azure Key Vault secret names are 1 to 127 characters: letters, digits and dashes.
    /// </summary>
    [GeneratedRegex("^[0-9A-Za-z-]{1,127}$")]
    private static partial Regex ValidNamePattern();

    private const string LegacyValueKey = "value";

    public async Task<IDictionary<string, string?>> GetSecretAsync(string path, string mountPoint, CancellationToken cancellationToken = default)
    {
        var prefix = BuildSecretName(mountPoint, path) + "-";
        var result = new Dictionary<string, string?>();

        await foreach (var properties in secretClient.GetPropertiesOfSecretsAsync(cancellationToken).WithCancellation(cancellationToken))
        {
            if (!properties.Name.StartsWith(prefix, StringComparison.Ordinal) || properties.Enabled == false)
                continue;

            var secret = await secretClient.GetSecretAsync(properties.Name, cancellationToken: cancellationToken);
            result[properties.Name[prefix.Length..]] = secret.Value.Value;
        }

        if (result.Count > 0)
            return result;

        // Secrets written by earlier versions are stored under the path name only.
        var legacy = await secretClient.GetSecretAsync(BuildSecretName(mountPoint, path), cancellationToken: cancellationToken);
        return new Dictionary<string, string?> { [LegacyValueKey] = legacy.Value.Value };
    }

    public async Task SetSecretAsync(string path, IDictionary<string, object> data, string mountPoint, CancellationToken cancellationToken = default)
    {
        foreach (var (key, value) in data)
        {
            var secretName = BuildSecretName(mountPoint, $"{path}/{key}");
            await secretClient.SetSecretAsync(secretName, value?.ToString(), cancellationToken);
        }
    }

    public Task<IReadOnlyList<string>> ListPathsAsync(string path, string mountPoint, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Azure Key Vault does not support path listing in the same way as OpenBao.");

    private static string BuildSecretName(string mountPoint, string path)
    {
        var name = $"{mountPoint}--{path}".Replace('/', '-');

        if (!ValidNamePattern().IsMatch(name))
            throw new ArgumentException(
                $"The secret name '{name}' is not valid for Azure Key Vault. Use only letters, digits and dashes, up to 127 characters.",
                nameof(path));

        return name;
    }
}
