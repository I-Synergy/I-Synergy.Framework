namespace ISynergy.Framework.KeyVault.Options;

/// <summary>
/// Configuration options for the local Vault state storage used to persist token and lease information.
/// </summary>
public class VaultStateOptions
{
    /// <summary>
    /// Gets or sets the directory path where Vault state files are stored.
    /// </summary>
    /// <value>A relative or absolute path to the state directory. Defaults to <c>.secrets/vault-state</c>.</value>
    public string StateDirectory { get; set; } = ".secrets/vault-state";

    /// <summary>
    /// Gets or sets a value indicating whether the root token stored in the vault-state file may be used when no other
    /// token is configured.
    /// </summary>
    /// <value>
    /// <c>false</c> by default. When <c>true</c>, the file is read only in the Development environment
    /// (<c>DOTNET_ENVIRONMENT</c> or <c>ASPNETCORE_ENVIRONMENT</c> is <c>Development</c>); elsewhere the token
    /// provider refuses with an exception. Earlier versions read the file silently, so this is a breaking change.
    /// </value>
    public bool AllowRootTokenFallback { get; set; }
}
