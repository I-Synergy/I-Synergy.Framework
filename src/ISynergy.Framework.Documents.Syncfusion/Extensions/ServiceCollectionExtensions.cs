using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Documents.Abstractions.Services;
using ISynergy.Framework.Documents.Syncfusion.Options;
using ISynergy.Framework.Documents.Syncfusion.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Globalization.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ISynergy.Framework.Documents.Syncfusion.Extensions;

/// <summary>
/// Service collection extensions for Syncfusion document service.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Syncfusion document service integration.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="prefix">Optional configuration section prefix.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <remarks>
    /// <para>
    /// <strong>AOT/Trimming notice:</strong> This method registers <see cref="DocumentService"/>, which depends
    /// on Syncfusion DocIO, DocIORenderer, and XlsIO libraries. Those libraries use reflection internally for
    /// MailMerge and document processing and require dynamic code generation. Applications targeting
    /// <c>&lt;PublishAot&gt;true&lt;/PublishAot&gt;</c> cannot use this library and should implement a native
    /// document generation alternative. Monitor Syncfusion release notes for future AOT/NativeAOT support.
    /// </para>
    /// <para>
    /// <strong>Telemetry:</strong> Syncfusion usage telemetry is disabled for the whole process. Set
    /// <c>SyncfusionLicenseOptions:EnableTelemetry</c> to <c>true</c> to leave it as Syncfusion configures it.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddDocumentsIntegration(this IServiceCollection services, IConfiguration configuration, string prefix = "")
    {
        var section = configuration.GetSection($"{prefix}{nameof(SyncfusionLicenseOptions)}");

        if (!section.GetParsable(nameof(SyncfusionLicenseOptions.EnableTelemetry), false))
            global::Syncfusion.Telemetry.Telemetry.Disable();

        services.AddOptions();
        services.ConfigureFromSection<SyncfusionLicenseOptions>(section, BindOptions);
        services.TryAddSingleton<ILanguageService, LanguageService>();
        services.TryAddSingleton<IDocumentService, DocumentService>();

        return services;
    }

    private static void BindOptions(SyncfusionLicenseOptions o, IConfiguration s)
    {
        o.LicenseKey = s.GetString(nameof(SyncfusionLicenseOptions.LicenseKey), o.LicenseKey);
        o.EnableTelemetry = s.GetParsable(nameof(SyncfusionLicenseOptions.EnableTelemetry), o.EnableTelemetry);
    }
}
