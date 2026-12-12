using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Mail.Abstractions.Services;
using ISynergy.Framework.Mail.SendGrid.Options;
using ISynergy.Framework.Mail.SendGrid.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ISynergy.Framework.Mail.SendGrid.Extensions;

/// <summary>
/// Service collection extensions for SendGrid mail integration.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds SendGrid mail integration.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="prefix">Optional configuration section prefix.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <remarks>
    /// <para>
    /// <strong>AOT/Trimming notice:</strong> SendGrid SDK v9.x uses <c>Newtonsoft.Json</c> for serialization,
    /// which is not AOT-compatible. Applications targeting <c>&lt;PublishAot&gt;true&lt;/PublishAot&gt;</c>
    /// should use <c>ISynergy.Framework.Mail.Microsoft365</c> as an alternative. For non-AOT applications,
    /// suppress <c>IL2026</c> and <c>IL3050</c> warnings at this call site with a justification comment.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddSendGridMailIntegration(this IServiceCollection services, IConfiguration configuration, string prefix = "")
    {
        services.AddOptions();
        services.ConfigureFromSection<SendGridMailOptions>(configuration.GetSection($"{prefix}{nameof(SendGridMailOptions)}"), BindOptions);
        services.TryAddSingleton<IMailService, SendGridMailService>();
        return services;
    }

    private static void BindOptions(SendGridMailOptions o, IConfiguration s)
    {
        o.ClientId = s.GetNullableString(nameof(SendGridMailOptions.ClientId), o.ClientId);
        o.ClientSecret = s.GetNullableString(nameof(SendGridMailOptions.ClientSecret), o.ClientSecret);
        o.Endpoint = s.GetNullableString(nameof(SendGridMailOptions.Endpoint), o.Endpoint);
        o.EmailAddress = s.GetString(nameof(SendGridMailOptions.EmailAddress), o.EmailAddress);
        o.Sender = s.GetString(nameof(SendGridMailOptions.Sender), o.Sender);
        o.Key = s.GetString(nameof(SendGridMailOptions.Key), o.Key);
    }
}
