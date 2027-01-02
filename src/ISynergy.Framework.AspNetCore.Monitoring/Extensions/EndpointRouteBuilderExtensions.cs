using ISynergy.Framework.AspNetCore.Monitoring.Hubs;
using ISynergy.Framework.AspNetCore.Monitoring.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.AspNetCore.Monitoring.Extensions;

/// <summary>
/// Endpoint extensions for monitoring with SignalR.
/// </summary>
public static class EndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps the monitor hub at <c>/monitor</c>. It requires authentication with the scheme in
    /// <see cref="MonitorSignalROptions.AuthenticationScheme"/> (OpenIddict validation by default).
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <returns>The builder of the hub endpoint, for example to add a rate limit or a CORS policy.</returns>
    /// <remarks>
    /// With <see cref="MonitorSignalROptions.AllowAnonymous"/> the same scheme still reads the token when there is one,
    /// so a signed-in user is recognized. No other scheme is used: the cookie of a visitor never signs in a connection.
    /// </remarks>
    public static HubEndpointConventionBuilder MapMonitorSignalR(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<MonitorSignalROptions>>().Value;

        var hub = endpoints.MapHub<MonitorHub>(
            "/monitor",
            dispatcher => dispatcher.CloseOnAuthenticationExpiration = options.CloseOnAuthenticationExpiration);

        if (options.AllowAnonymous)
            hub.RequireAuthorization(CreateAnonymousPolicy(options.AuthenticationScheme));
        else if (string.IsNullOrEmpty(options.AuthenticationScheme))
            hub.RequireAuthorization();
        else
            hub.RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = options.AuthenticationScheme });

        return hub;
    }

    /// <summary>Reads the token with the given scheme and lets a request without one pass.</summary>
    private static AuthorizationPolicy CreateAnonymousPolicy(string? scheme)
    {
        var policy = new AuthorizationPolicyBuilder().RequireAssertion(static _ => true);

        if (!string.IsNullOrEmpty(scheme))
            policy.AddAuthenticationSchemes(scheme);

        return policy.Build();
    }
}
