using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.AspNetCore.Extensions;

/// <summary>
/// Extensions for mapping the default endpoints of a web application.
/// </summary>
public static class WebApplicationExtensions
{
    /// <summary>
    /// The name of the output cache and request timeout policies that the health routes use.
    /// <see cref="ServiceCollectionExtensions.AddDefaultHealthPolicies"/> registers them.
    /// </summary>
    internal const string HealthChecksPolicyName = "HealthChecks";

    private static readonly ProducesResponseTypeMetadata HealthyResponse =
        new(StatusCodes.Status200OK, typeof(string), ["text/plain"]);

    private static readonly ProducesResponseTypeMetadata UnhealthyResponse =
        new(StatusCodes.Status503ServiceUnavailable, typeof(string), ["text/plain"]);

    /// <summary>
    /// Maps the health check endpoints: <c>/health</c>, where all health checks must pass, and <c>/alive</c>,
    /// where only the health checks tagged "live" must pass. Both routes answer 200 when healthy and 503 when unhealthy.
    /// </summary>
    /// <param name="app">The web application.</param>
    /// <returns>The web application for chaining.</returns>
    /// <remarks>
    /// The routes use the output cache and request timeout policy named "HealthChecks". Call
    /// <see cref="ServiceCollectionExtensions.AddDefaultHealthPolicies"/> on the service collection before the
    /// application is built to register that policy.
    /// </remarks>
    public static WebApplication MapDefaultHealthEndpoints(this WebApplication app)
    {
        var healthChecks = app.MapGroup("");

        healthChecks
            .CacheOutput(HealthChecksPolicyName)
            .WithRequestTimeout(HealthChecksPolicyName);

        // All health checks must pass for app to be
        // considered ready to accept traffic after starting
        healthChecks
            .MapHealthChecks("/health")
            .WithMetadata(HealthyResponse, UnhealthyResponse);

        // Only health checks tagged with the "live" tag
        // must pass for app to be considered alive
        healthChecks
            .MapHealthChecks("/alive", new()
            {
                Predicate = static r => r.Tags.Contains("live")
            })
            .WithMetadata(HealthyResponse, UnhealthyResponse);

        return app;
    }
}
