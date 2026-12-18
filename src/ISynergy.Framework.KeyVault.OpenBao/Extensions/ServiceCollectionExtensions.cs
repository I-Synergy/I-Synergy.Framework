using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.KeyVault.Abstractions.Services;
using ISynergy.Framework.KeyVault.OpenBao.Services;
using ISynergy.Framework.KeyVault.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using VaultSharp;
using VaultSharp.V1.AuthMethods;
using VaultSharp.V1.AuthMethods.AppRole;
using VaultSharp.V1.AuthMethods.Token;

namespace ISynergy.Framework.KeyVault.OpenBao.Extensions;

/// <summary>
/// Service collection extensions for OpenBao Key Vault integration.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds OpenBao Key Vault integration.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Registers <see cref="KeyVaultOptions"/> from the <c>KeyVaultOptions</c> configuration section
    /// and <see cref="VaultStateOptions"/> from the <c>VaultStateOptions</c> configuration section.
    /// </para>
    /// <para>
    /// Authentication: when <see cref="KeyVaultOptions.AppRoleRoleId"/> is set, the client logs in with AppRole
    /// (<c>auth/{AppRoleMountPath}/login</c>) and the token provider is not called. Otherwise the token comes from
    /// <see cref="IVaultTokenProvider"/>. The vault-state root-token fallback is off unless
    /// <see cref="VaultStateOptions.AllowRootTokenFallback"/> is set, and it is refused outside Development.
    /// </para>
    /// <para>
    /// <strong>AOT/Trimming notice:</strong> VaultSharp uses reflection-based JSON serialization internally
    /// and does not currently carry full Native AOT annotations. Applications targeting
    /// <c>&lt;PublishAot&gt;true&lt;/PublishAot&gt;</c> should suppress <c>IL2026</c> and <c>IL3050</c>
    /// warnings at the call site or consider using <c>ISynergy.Framework.KeyVault.Azure</c> with an explicit
    /// credential type, which is fully AOT-safe.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddOpenBaoKeyVaultIntegration(this IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureFromSection<KeyVaultOptions>(configuration.GetSection(nameof(KeyVaultOptions)), BindOptions, watchChanges: true);
        services.ConfigureFromSection<VaultStateOptions>(configuration.GetSection(nameof(VaultStateOptions)), BindOptions, watchChanges: true);

        services.TryAddSingleton<IVaultTokenProvider, OpenBaoVaultTokenProvider>();
        services.TryAddSingleton<IKeyVaultService>(sp =>
        {
            var keyVaultOptions = sp.GetRequiredService<IOptions<KeyVaultOptions>>().Value;

            if (string.IsNullOrWhiteSpace(keyVaultOptions.Uri))
                throw new InvalidOperationException($"{nameof(KeyVaultOptions)}:{nameof(KeyVaultOptions.Uri)} is not configured.");

            var client = new VaultClient(new VaultClientSettings(keyVaultOptions.Uri, CreateAuthMethod(sp, keyVaultOptions)));

            return new OpenBaoKeyVaultService(client);
        });
        return services;
    }

    private static IAuthMethodInfo CreateAuthMethod(IServiceProvider serviceProvider, KeyVaultOptions keyVaultOptions)
    {
        if (string.IsNullOrWhiteSpace(keyVaultOptions.AppRoleRoleId))
            return new TokenAuthMethodInfo(serviceProvider.GetRequiredService<IVaultTokenProvider>().GetToken());

        if (string.IsNullOrWhiteSpace(keyVaultOptions.AppRoleSecretId))
            throw new InvalidOperationException(
                $"{nameof(KeyVaultOptions)}:{nameof(KeyVaultOptions.AppRoleSecretId)} is required when {nameof(KeyVaultOptions.AppRoleRoleId)} is set.");

        return new AppRoleAuthMethodInfo(keyVaultOptions.AppRoleRoleId, keyVaultOptions.AppRoleSecretId, keyVaultOptions.AppRoleMountPath);
    }

    private static void BindOptions(KeyVaultOptions o, IConfiguration s)
    {
        o.Uri = s.GetString(nameof(KeyVaultOptions.Uri), o.Uri);
        // The configuration key of the legacy token setting (KeyVaultOptions:Token).
        o.LegacyToken = s.GetString("Token", o.LegacyToken);
        o.AppRoleRoleId = s.GetString(nameof(KeyVaultOptions.AppRoleRoleId), o.AppRoleRoleId);
        o.AppRoleSecretId = s.GetString(nameof(KeyVaultOptions.AppRoleSecretId), o.AppRoleSecretId);
        o.AppRoleMountPath = s.GetString(nameof(KeyVaultOptions.AppRoleMountPath), o.AppRoleMountPath);
    }

    private static void BindOptions(VaultStateOptions o, IConfiguration s)
    {
        o.StateDirectory = s.GetString(nameof(VaultStateOptions.StateDirectory), o.StateDirectory);
        o.AllowRootTokenFallback = s.GetParsable(nameof(VaultStateOptions.AllowRootTokenFallback), o.AllowRootTokenFallback);
    }
}
