using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.AspNetCore.Globalization.Constraints;
using ISynergy.Framework.AspNetCore.Globalization.Options;
using ISynergy.Framework.AspNetCore.Globalization.Providers;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Globalization.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ISynergy.Framework.AspNetCore.Globalization.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddGlobalization(this IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureFromSection<GlobalizationOptions>(configuration.GetSection(nameof(GlobalizationOptions)), BindOptions, watchChanges: true);
        services.TryAddSingleton<IHttpContextAccessor, HttpContextAccessor>();
        services.TryAddSingleton<ILanguageService, LanguageService>();
        services.TryAddSingleton<RouteDataRequestCultureProvider>();
        services.TryAddSingleton<CultureRouteConstraint>();
        services.AddLocalization();
        return services;
    }

    private static void BindOptions(GlobalizationOptions o, IConfiguration s)
    {
        o.DefaultCulture = s.GetString(nameof(GlobalizationOptions.DefaultCulture), o.DefaultCulture);
        o.SupportedCultures = s.GetStringArray(nameof(GlobalizationOptions.SupportedCultures), o.SupportedCultures);
        o.ProviderType = s.GetEnum(nameof(GlobalizationOptions.ProviderType), o.ProviderType);
    }
}
