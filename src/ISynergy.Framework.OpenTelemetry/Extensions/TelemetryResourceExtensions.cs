using ISynergy.Framework.Core.Abstractions.Services;
using OpenTelemetry.Resources;

namespace ISynergy.Framework.OpenTelemetry.Extensions;

/// <summary>
/// Extension methods that tell the telemetry backend which application or service it hears from.
/// </summary>
public static class TelemetryResourceExtensions
{
    /// <summary>
    /// Adds the name and version of a service. The name is that of its assembly, for example <c>MyProduct.Service.Api</c>, so the
    /// services, jobs and applications of one product are told apart without any setting.
    /// </summary>
    /// <param name="resourceBuilder">The resource builder.</param>
    /// <param name="infoService">The information about the application.</param>
    /// <returns>The resource builder for chaining.</returns>
    public static ResourceBuilder AddApplication(this ResourceBuilder resourceBuilder, IInfoService infoService) =>
        resourceBuilder.AddApplication(infoService, platform: null);

    /// <summary>
    /// Adds the name and version of an application that runs on the device of a user. The platform is part of the name, for example
    /// <c>MyProduct.App (Android)</c>, because the backend shows no reliable platform itself.
    /// </summary>
    /// <param name="resourceBuilder">The resource builder.</param>
    /// <param name="infoService">The information about the application.</param>
    /// <returns>The resource builder for chaining.</returns>
    public static ResourceBuilder AddClientApplication(this ResourceBuilder resourceBuilder, IInfoService infoService) =>
        resourceBuilder.AddApplication(infoService, GetPlatform());

    internal static ResourceBuilder AddApplication(this ResourceBuilder resourceBuilder, IInfoService infoService, string? platform)
    {
        var name = string.IsNullOrWhiteSpace(infoService.ApplicationName) ? infoService.ProductName : infoService.ApplicationName;

        return resourceBuilder.AddService(
            serviceName: platform is null ? name : $"{name} ({platform})",
            serviceVersion: infoService.ProductVersion.ToString());
    }

    private static string? GetPlatform()
    {
        // Mac Catalyst comes first: there IsIOS() is true as well.
        if (OperatingSystem.IsMacCatalyst() || OperatingSystem.IsMacOS()) return "macOS";
        if (OperatingSystem.IsIOS()) return "iOS";
        if (OperatingSystem.IsAndroid()) return "Android";
        if (OperatingSystem.IsWindows()) return "Windows";
        if (OperatingSystem.IsBrowser()) return "Browser";
        return OperatingSystem.IsLinux() ? "Linux" : null;
    }
}
