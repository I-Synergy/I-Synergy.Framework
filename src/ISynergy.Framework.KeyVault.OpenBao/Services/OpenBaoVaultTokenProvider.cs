using ISynergy.Framework.KeyVault.Abstractions.Services;
using ISynergy.Framework.KeyVault.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace ISynergy.Framework.KeyVault.OpenBao.Services;

/// <summary>
/// Provides the vault token for OpenBao. The token is resolved from configuration, or, only when explicitly enabled and
/// only in the Development environment, from the root token in a local vault-state file.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Resolution order:</strong>
/// </para>
/// <list type="number">
///   <item><description>
///     <c>KeyVaultOptions:Token</c>, when non-empty. Map the <c>VAULT_TOKEN</c> environment variable to this setting in
///     configuration; the library does not read the variable itself. This is an explicit configuration and is not gated.
///   </description></item>
///   <item><description>
///     The root token in <c>vault-state.json</c> under <see cref="VaultStateOptions.StateDirectory"/>. This step runs only
///     when <see cref="VaultStateOptions.AllowRootTokenFallback"/> is <c>true</c> and the environment is <c>Development</c>
///     (<c>DOTNET_ENVIRONMENT</c>, then <c>ASPNETCORE_ENVIRONMENT</c>). Every other case throws. A warning is logged when
///     the file is read.
///   </description></item>
/// </list>
/// <para>
/// Production deployments should authenticate with AppRole: set <see cref="KeyVaultOptions.AppRoleRoleId"/> and
/// <see cref="KeyVaultOptions.AppRoleSecretId"/>. The OpenBao registration then uses AppRole and does not call this provider.
/// </para>
/// </remarks>
public sealed class OpenBaoVaultTokenProvider : IVaultTokenProvider
{
    private const string DevelopmentEnvironment = "Development";

    private readonly IOptions<KeyVaultOptions> _keyVaultOptions;
    private readonly IOptions<VaultStateOptions> _vaultStateOptions;
    private readonly ILogger<OpenBaoVaultTokenProvider>? _logger;
    private readonly Func<string?> _environmentName;

    /// <summary>
    /// Initializes a new instance of <see cref="OpenBaoVaultTokenProvider"/>.
    /// </summary>
    /// <param name="keyVaultOptions">The Key Vault options.</param>
    /// <param name="vaultStateOptions">The vault-state options.</param>
    /// <param name="logger">Optional logger used for the warning when the vault-state fallback is read.</param>
    public OpenBaoVaultTokenProvider(
        IOptions<KeyVaultOptions> keyVaultOptions,
        IOptions<VaultStateOptions> vaultStateOptions,
        ILogger<OpenBaoVaultTokenProvider>? logger = null)
        : this(keyVaultOptions, vaultStateOptions, logger, ReadEnvironmentName)
    {
    }

    internal OpenBaoVaultTokenProvider(
        IOptions<KeyVaultOptions> keyVaultOptions,
        IOptions<VaultStateOptions> vaultStateOptions,
        ILogger<OpenBaoVaultTokenProvider>? logger,
        Func<string?> environmentName)
    {
        _keyVaultOptions = keyVaultOptions;
        _vaultStateOptions = vaultStateOptions;
        _logger = logger;
        _environmentName = environmentName;
    }

    /// <summary>
    /// Retrieves the token used to authenticate with the OpenBao vault.
    /// </summary>
    /// <returns>The token string required to authenticate vault API calls.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when no explicit token is configured and the vault-state fallback is disabled, when the fallback is enabled
    /// outside the Development environment, when the state file does not exist, or when it has no <c>RootToken</c> property.
    /// </exception>
    public string GetToken()
    {
        // 1. Explicit token in options, read from the internal backing store because the public Token property is obsolete.
        var token = _keyVaultOptions.Value.LegacyToken;

        if (!string.IsNullOrWhiteSpace(token))
            return token;

        var vaultState = _vaultStateOptions.Value;

        if (!vaultState.AllowRootTokenFallback)
            throw new InvalidOperationException(
                "No OpenBao token is configured. Configure AppRole (KeyVaultOptions:AppRoleRoleId and KeyVaultOptions:AppRoleSecretId), " +
                "set KeyVaultOptions:Token, or, in Development only, set VaultStateOptions:AllowRootTokenFallback to true.");

        var environment = _environmentName();

        if (!string.Equals(environment, DevelopmentEnvironment, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"The vault-state root-token fallback is refused outside the Development environment (current environment: '{environment ?? "not set"}'). " +
                "Use AppRole or KeyVaultOptions:Token instead.");

        // 2. Resolve the state directory.
        var stateDirectory = vaultState.StateDirectory;

        if (stateDirectory.StartsWith("~/", StringComparison.Ordinal) || stateDirectory.StartsWith("~\\", StringComparison.Ordinal))
            stateDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                stateDirectory[2..]);

        var stateFilePath = Path.Combine(stateDirectory, "vault-state.json");

        if (!File.Exists(stateFilePath))
            throw new InvalidOperationException(
                $"KeyVaultOptions:Token is not configured and vault state file was not found at '{stateFilePath}'.");

        _logger?.LogWarning(
            "Using the root token from the vault-state file at '{StateFilePath}'. This Development-only fallback is not for other environments; use AppRole or KeyVaultOptions:Token instead.",
            stateFilePath);

        using var doc = JsonDocument.Parse(File.ReadAllText(stateFilePath));
        var rootToken = doc.RootElement.GetProperty("RootToken").GetString()
            ?? throw new InvalidOperationException("RootToken is missing from vault state file.");

        return rootToken;
    }

    private static string? ReadEnvironmentName() =>
        Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
        ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
}
