using ISynergy.Framework.Printer.Label.Abstractions.Services;
using ISynergy.Framework.Printer.Label.Dymo.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ISynergy.Framework.Printer.Label.Dymo.Extensions;

/// <summary>
/// Service collection extensions for Dymo label printer.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Dymo label printer integration.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <remarks>
    /// <para>
    /// <strong>AOT/Trimming notice:</strong> This method registers <see cref="LabelPrinterService"/>, which depends
    /// on DYMO.Connect.SDK. The library does not claim Native AOT or trimming compatibility and has not been run under
    /// either. Use it in an application published without Native AOT.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddDymoPrinterLabelIntegration(this IServiceCollection services)
    {
        services.TryAddSingleton<ILabelPrinterService, LabelPrinterService>();
        return services;
    }
}
