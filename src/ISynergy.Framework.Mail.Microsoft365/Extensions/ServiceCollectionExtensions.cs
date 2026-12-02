using Azure.Core;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Mail.Abstractions.Services;
using ISynergy.Framework.Mail.Microsoft365.Options;
using ISynergy.Framework.Mail.Microsoft365.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ISynergy.Framework.Mail.Microsoft365.Extensions;

/// <summary>
/// Service collection extensions for Microsoft 365 mail integration.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Microsoft 365 mail integration using the Microsoft Graph API.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="prefix">Optional configuration section prefix.</param>
    /// <param name="credential">
    /// Optional credential for identity-based authentication. When supplied it takes precedence over
    /// managed identity created from <see cref="Microsoft365MailOptions.ManagedIdentityClientId"/> and
    /// over the client secret.
    /// </param>
    /// <returns>The service collection for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Identity-based authentication is the primary mechanism: it is used when a credential is
    /// supplied, when <see cref="Microsoft365MailOptions.UseManagedIdentity"/> is set, or when no
    /// client secret is configured. The client secret remains the fallback.
    /// </para>
    /// <para>
    /// <strong>AOT/Trimming notice:</strong> This method registers <see cref="Microsoft365MailService"/>, which depends on
    /// <c>GraphServiceClient</c> from the Microsoft.Graph SDK. That SDK uses reflection-based JSON serialization
    /// internally. Applications targeting <c>&lt;PublishAot&gt;true&lt;/PublishAot&gt;</c> should suppress
    /// <c>IL2026</c> warnings at this call site or verify that the installed Microsoft.Graph version ships with
    /// full AOT annotations.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddMicrosoft365MailIntegration(
        this IServiceCollection services,
        IConfiguration configuration,
        string prefix = "",
        TokenCredential? credential = null)
    {
        services.AddOptions();
        services.ConfigureFromSection<Microsoft365MailOptions>(configuration.GetSection($"{prefix}MailOptions"), BindOptions);

        if (credential is not null)
            services.TryAddSingleton(credential);

        services.TryAddSingleton<IMailService, Microsoft365MailService>();
        return services;
    }

    private static void BindOptions(Microsoft365MailOptions o, IConfiguration s)
    {
        o.ClientId = s.GetNullableString(nameof(Microsoft365MailOptions.ClientId), o.ClientId);
        o.ClientSecret = s.GetNullableString(nameof(Microsoft365MailOptions.ClientSecret), o.ClientSecret);
        o.Endpoint = s.GetNullableString(nameof(Microsoft365MailOptions.Endpoint), o.Endpoint);
        o.EmailAddress = s.GetString(nameof(Microsoft365MailOptions.EmailAddress), o.EmailAddress);
        o.Sender = s.GetString(nameof(Microsoft365MailOptions.Sender), o.Sender);
        o.TenantId = s.GetString(nameof(Microsoft365MailOptions.TenantId), o.TenantId);
        o.Scopes = s.GetStringArray(nameof(Microsoft365MailOptions.Scopes), o.Scopes);
        o.UseManagedIdentity = s.GetParsable(nameof(Microsoft365MailOptions.UseManagedIdentity), o.UseManagedIdentity);
        o.ManagedIdentityClientId = s.GetNullableString(nameof(Microsoft365MailOptions.ManagedIdentityClientId), o.ManagedIdentityClientId);
    }
}
