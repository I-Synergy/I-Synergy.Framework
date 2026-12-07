namespace ISynergy.Framework.KeyVault.Options;

/// <summary>
/// Configuration options for connecting to a HashiCorp Vault instance.
/// </summary>
public class KeyVaultOptions
{
    /// <summary>
    /// Gets or sets the URI of the Vault server.
    /// </summary>
    /// <value>The fully-qualified URI of the Vault server (e.g. <c>https://vault.example.com:8200</c>).</value>
    public string Uri { get; set; } = string.Empty;

    /// <summary>
    /// Legacy authentication token, bound from the <c>KeyVaultOptions:Token</c> configuration key only.
    /// Internal: only the OpenBao provider reads it, so the legacy configuration keeps working without a public property.
    /// </summary>
    internal string LegacyToken { get; set; } = string.Empty;
}
