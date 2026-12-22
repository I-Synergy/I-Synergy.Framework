using ISynergy.Framework.KeyVault.Abstractions.Services;
using System.Buffers;
using VaultSharp;

namespace ISynergy.Framework.KeyVault.OpenBao.Services;

/// <summary>
/// Stores secrets in the OpenBao KV v2 engine. The path and the mount point become part of the request URL, so every
/// segment is validated before a request is sent: empty, <c>.</c> and <c>..</c> segments and the characters
/// <c>%</c>, <c>?</c>, <c>#</c>, <c>\</c> and control characters are rejected with <see cref="ArgumentException"/>.
/// </summary>
internal sealed class OpenBaoKeyVaultService(IVaultClient vaultClient) : IKeyVaultService
{
    private static readonly SearchValues<char> ForbiddenCharacters = SearchValues.Create("%?#\\");

    public async Task<IDictionary<string, string?>> GetSecretAsync(string path, string mountPoint, CancellationToken cancellationToken = default)
    {
        ValidateSegments(mountPoint, nameof(mountPoint));
        ValidateSegments(path, nameof(path));

        var secret = await vaultClient.V1.Secrets.KeyValue.V2
            .ReadSecretAsync<Dictionary<string, string>>(path, mountPoint: mountPoint)
            .WaitAsync(cancellationToken);
        return secret.Data.Data.ToDictionary<KeyValuePair<string, string>, string, string?>(k => k.Key, v => v.Value);
    }

    public async Task SetSecretAsync(string path, IDictionary<string, object> data, string mountPoint, CancellationToken cancellationToken = default)
    {
        ValidateSegments(mountPoint, nameof(mountPoint));
        ValidateSegments(path, nameof(path));

        await vaultClient.V1.Secrets.KeyValue.V2
            .WriteSecretAsync(path, data, mountPoint: mountPoint)
            .WaitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListPathsAsync(string path, string mountPoint, CancellationToken cancellationToken = default)
    {
        ValidateSegments(mountPoint, nameof(mountPoint));

        // Listing accepts the root (an empty path) and one trailing slash, the form a listing returns for folders.
        if (!string.IsNullOrEmpty(path))
            ValidateSegments(path.EndsWith('/') ? path[..^1] : path, nameof(path));

        var result = await vaultClient.V1.Secrets.KeyValue.V2
            .ReadSecretPathsAsync(path, mountPoint: mountPoint)
            .WaitAsync(cancellationToken);
        return result.Data.Keys.ToList();
    }

    private static void ValidateSegments(string value, string paramName)
    {
        ArgumentNullException.ThrowIfNull(value, paramName);

        if (value.AsSpan().ContainsAny(ForbiddenCharacters) || value.Any(char.IsControl))
            throw new ArgumentException("The value must not contain '%', '?', '#', '\\' or control characters.", paramName);

        foreach (var segment in value.Split('/'))
        {
            if (string.IsNullOrWhiteSpace(segment) || segment.Trim() is "." or "..")
                throw new ArgumentException("The value must not contain empty, '.' or '..' segments.", paramName);
        }
    }
}
