using Microsoft.Extensions.DependencyInjection;
using System;

namespace ISynergy.Framework.AspNetCore.Extensions;

/// <summary>
/// Extensions for registering the services that the framework's default endpoints depend on.
/// </summary>
public static class ServiceCollectionExtensions
{
    private static readonly TimeSpan HealthPolicyDuration = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Registers the output cache and request timeout policies named "HealthChecks" that
    /// <see cref="WebApplicationExtensions.MapDefaultHealthEndpoints"/> applies to the health routes.
    /// The output cache entry and the request timeout both last 5 seconds.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <remarks>
    /// Call this before the application is built. The request timeouts middleware (<c>UseRequestTimeouts</c>)
    /// fails a health request when the policy is missing, so an application that uses that middleware
    /// must call this method. A policy with the same name registered elsewhere is replaced by the last registration.
    /// </remarks>
    public static IServiceCollection AddDefaultHealthPolicies(this IServiceCollection services)
    {
        services.AddOutputCache(options =>
            options.AddPolicy(WebApplicationExtensions.HealthChecksPolicyName, policy => policy.Expire(HealthPolicyDuration)));

        services.AddRequestTimeouts(options =>
            options.AddPolicy(WebApplicationExtensions.HealthChecksPolicyName, HealthPolicyDuration));

        return services;
    }
}
