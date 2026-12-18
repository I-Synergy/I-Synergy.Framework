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

    /// <summary>
    /// Gets or sets the AppRole role ID. When set together with <see cref="AppRoleSecretId"/>, the OpenBao client
    /// authenticates through <c>auth/{AppRoleMountPath}/login</c> and the token options are not used.
    /// </summary>
    /// <value>The AppRole role ID. Empty when AppRole is not used.</value>
    public string AppRoleRoleId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the AppRole secret ID. Supply it from an environment variable or a secret store, never from source control.
    /// </summary>
    /// <value>The AppRole secret ID. Required when <see cref="AppRoleRoleId"/> is set.</value>
    public string AppRoleSecretId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the mount path of the AppRole auth method.
    /// </summary>
    /// <value>The mount path. Defaults to <c>approle</c>.</value>
    public string AppRoleMountPath { get; set; } = "approle";
}
