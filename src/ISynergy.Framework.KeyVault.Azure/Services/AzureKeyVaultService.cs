using System.Text.RegularExpressions;
using Azure;
using Azure.Security.KeyVault.Secrets;
using ISynergy.Framework.KeyVault.Abstractions.Services;

namespace ISynergy.Framework.KeyVault.Azure.Services;

/// <summary>
/// Stores secrets in Azure Key Vault. Key Vault has flat secret names, so each field of a secret is stored as its own
/// secret named <c>{mountPoint}--{path}-{key}</c>, with '/' replaced by '-'. Every field written by this version also
/// carries the tags <c>isynergy-mount</c>, <c>isynergy-path</c> and <c>isynergy-key</c>, which record the exact address
/// it was written for. <see cref="GetSecretAsync"/> returns a tagged field only for the exact path it was written for,
/// so a read of <c>app</c> never returns the fields of <c>app/db</c> or <c>app-db</c>. A secret without these tags
/// (written by earlier versions) is matched by name prefix, which cannot tell a path from a key that contains a dash;
/// it is returned as before. A secret stored under the name of the path alone (<c>{mountPoint}--{path}</c>) is still
/// read when it carries no tags, and is returned under the key <c>value</c>.
/// </summary>
internal sealed partial class AzureKeyVaultService(SecretClient secretClient) : IKeyVaultService
{
    /// <summary>
    /// Azure Key Vault secret names are 1 to 127 characters: letters, digits and dashes.
    /// </summary>
    [GeneratedRegex("^[0-9A-Za-z-]{1,127}$")]
    private static partial Regex ValidNamePattern();

    private const string LegacyValueKey = "value";
    private const string MountTag = "isynergy-mount";
    private const string PathTag = "isynergy-path";
    private const string KeyTag = "isynergy-key";

    public async Task<IDictionary<string, string?>> GetSecretAsync(string path, string mountPoint, CancellationToken cancellationToken = default)
    {
        var prefix = BuildSecretName(mountPoint, path) + "-";
        var result = new Dictionary<string, string?>();

        await foreach (var properties in secretClient.GetPropertiesOfSecretsAsync(cancellationToken).WithCancellation(cancellationToken))
        {
            if (properties.Enabled == false)
                continue;

            string key;
            if (IsTagged(properties))
            {
                // Tagged field: match the exact address it was written for, never by name parsing.
                if (!TryGetExactKey(properties, mountPoint, path, out key))
                    continue;
            }
            else
            {
                // Untagged (legacy) field: match by name prefix. A sibling path that shares the prefix can match here.
                if (!properties.Name.StartsWith(prefix, StringComparison.Ordinal))
                    continue;

                key = properties.Name[prefix.Length..];
            }

            var secret = await secretClient.GetSecretAsync(properties.Name, cancellationToken: cancellationToken);
            result[key] = secret.Value.Value;
        }

        if (result.Count > 0)
            return result;

        // Secrets written by earlier versions are stored under the path name only.
        var legacy = await secretClient.GetSecretAsync(BuildSecretName(mountPoint, path), cancellationToken: cancellationToken);

        // A tagged secret under this name is a field of another path and key, so for this path there is no secret.
        if (IsTagged(legacy.Value.Properties))
            throw new RequestFailedException(404, $"No secret was found for path '{path}' in mount point '{mountPoint}'.");

        return new Dictionary<string, string?> { [LegacyValueKey] = legacy.Value.Value };
    }

    public async Task SetSecretAsync(string path, IDictionary<string, object> data, string mountPoint, CancellationToken cancellationToken = default)
    {
        // Validate every field before the first write, so an invalid key does not leave a partial write behind.
        var names = new List<(string Name, string Key, string? Value)>();
        foreach (var (key, value) in data)
            names.Add((BuildSecretName(mountPoint, path, key), key, value?.ToString()));

        foreach (var (name, key, value) in names)
        {
            await EnsureNotOverwritingOtherAddressAsync(name, mountPoint, path, key, cancellationToken);

            var secret = new KeyVaultSecret(name, value);
            secret.Properties.Tags[MountTag] = mountPoint;
            secret.Properties.Tags[PathTag] = path;
            secret.Properties.Tags[KeyTag] = key;
            await secretClient.SetSecretAsync(secret, cancellationToken);
        }
    }

    public Task<IReadOnlyList<string>> ListPathsAsync(string path, string mountPoint, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Azure Key Vault does not support path listing in the same way as OpenBao.");

    private static bool IsTagged(SecretProperties properties) =>
        properties.Tags.ContainsKey(MountTag) || properties.Tags.ContainsKey(PathTag) || properties.Tags.ContainsKey(KeyTag);

    /// <summary>
    /// Returns true when a tagged secret was written for exactly this mount point, path and the key it carries.
    /// </summary>
    private static bool TryGetExactKey(SecretProperties properties, string mountPoint, string path, out string key)
    {
        key = string.Empty;

        if (!properties.Tags.TryGetValue(MountTag, out var tagMount) || !properties.Tags.TryGetValue(PathTag, out var tagPath)
            || !properties.Tags.TryGetValue(KeyTag, out var tagKey))
            return false;

        if (tagMount != mountPoint || tagPath != path || string.IsNullOrEmpty(tagKey))
            return false;

        // The name must be the one this address produces, so a tag can never point at a secret of another address.
        if (!string.Equals(properties.Name, ComposeName(mountPoint, path, tagKey), StringComparison.Ordinal))
            return false;

        key = tagKey;
        return true;
    }

    /// <summary>
    /// Refuses to overwrite a field that was written for a different path or key. Untagged (legacy) fields carry no
    /// owner, so they are overwritten as before. A caller that cannot read the secret skips this check.
    /// </summary>
    private async Task EnsureNotOverwritingOtherAddressAsync(string name, string mountPoint, string path, string key, CancellationToken cancellationToken)
    {
        KeyVaultSecret existing;
        try
        {
            existing = (await secretClient.GetSecretAsync(name, cancellationToken: cancellationToken)).Value;
        }
        catch (RequestFailedException exception) when (exception.Status is 404 or 403)
        {
            // 404: nothing to overwrite. 403: the caller may write but not read; the check cannot run.
            return;
        }

        if (!existing.Properties.Tags.ContainsKey(PathTag))
            return;

        if (!existing.Properties.Tags.TryGetValue(MountTag, out var tagMount) || !existing.Properties.Tags.TryGetValue(PathTag, out var tagPath)
            || !existing.Properties.Tags.TryGetValue(KeyTag, out var tagKey)
            || tagMount != mountPoint || tagPath != path || tagKey != key)
            throw new ArgumentException(
                $"The secret '{name}' already belongs to another path or key. Choose a different path or key.",
                nameof(path));
    }

    /// <summary>
    /// Builds the secret name for a path, or for a path and key, after validating every segment. Invalid input throws
    /// <see cref="ArgumentException"/> without a vault call.
    /// </summary>
    private static string BuildSecretName(string mountPoint, string path, string? key = null)
    {
        ValidateSegment(mountPoint, nameof(mountPoint), allowSlash: false);
        ValidateSegment(path, nameof(path), allowSlash: true);

        if (key is not null)
            ValidateSegment(key, nameof(key), allowSlash: false);

        return ComposeName(mountPoint, path, key);
    }

    private static string ComposeName(string mountPoint, string path, string? key)
    {
        var address = key is null ? path : $"{path}/{key}";
        var name = $"{mountPoint}--{address}".Replace('/', '-');

        if (!ValidNamePattern().IsMatch(name))
            throw new ArgumentException(
                $"The secret name '{name}' is not valid for Azure Key Vault. Use only letters, digits and dashes, up to 127 characters.",
                nameof(path));

        return name;
    }

    /// <summary>
    /// Rejects input whose dashed name would be ambiguous: empty segments, a double dash (the mount separator), or a
    /// leading or trailing dash. A key may not contain '/', because that would name a deeper path.
    /// </summary>
    private static void ValidateSegment(string value, string paramName, bool allowSlash)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("The value must not be empty.", paramName);

        if (!allowSlash && value.Contains('/'))
            throw new ArgumentException("The value must not contain '/'.", paramName);

        if (allowSlash && value.Split('/').Any(string.IsNullOrEmpty))
            throw new ArgumentException("The path must not contain empty segments.", paramName);

        var dashed = value.Replace('/', '-');

        if (dashed.Contains("--", StringComparison.Ordinal) || dashed.StartsWith('-') || dashed.EndsWith('-'))
            throw new ArgumentException("The value must not contain '--' or start or end with '-'.", paramName);
    }
}
