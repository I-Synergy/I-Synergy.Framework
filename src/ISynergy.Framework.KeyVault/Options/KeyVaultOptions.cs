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
    /// Gets or sets the authentication token used to access the Vault server.
    /// </summary>
    /// <value>A valid Vault token string.</value>
    /// <remarks>
    /// <strong>Security notice:</strong> This property is provided for backward compatibility and local
    /// development scenarios only. In production, prefer sourcing the token exclusively from the
    /// <c>VAULT_TOKEN</c> environment variable or from an <c>IVaultTokenProvider</c> implementation
    /// (e.g. AppRole auth). Never place a production Vault token in <c>appsettings.json</c> or
    /// any plain-text configuration file that may be committed to source control.
    /// </remarks>
    // S1133: kept for backward compatibility; applications still bind existing configuration files.
    #pragma warning disable S1133 // obsolete public API kept for backward compatibility
    [Obsolete("Source the Vault token from the VAULT_TOKEN environment variable or an IVaultTokenProvider. Storing tokens in configuration is a security risk.")]
    public string Token
    {
        get => LegacyToken;
        set => LegacyToken = value;
    }

    /// <summary>
    /// Backing store of the obsolete <see cref="Token"/>. Internal: only the OpenBao provider reads and binds it, so the
    /// legacy configuration keeps working without the library itself using an obsolete member.
    /// </summary>
    internal string LegacyToken { get; set; } = string.Empty;
    #pragma warning restore S1133
}
