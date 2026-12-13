using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NugetUnlister.Abstractions;
using NugetUnlister.Options;
using NugetUnlister.Services;

namespace NugetUnlister.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddNugetServiceIntegrations(this IServiceCollection services, IConfiguration configuration)
    {
        // Read the value directly: ConfigurationBinder.Bind needs reflection, which is not trim or AOT safe.
        services.Configure<NugetOptions>(options =>
            options.ApiKey = configuration.GetSection(nameof(NugetOptions))[nameof(NugetOptions.ApiKey)] ?? string.Empty);
        services.TryAddScoped<INugetService, NugetService>();
        return services;
    }
}
