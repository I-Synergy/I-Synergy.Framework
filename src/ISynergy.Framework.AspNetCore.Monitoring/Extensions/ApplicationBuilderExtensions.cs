using ISynergy.Framework.AspNetCore.Monitoring.Hubs;
using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.Core.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.AspNetCore.Monitoring.Extensions;

public static class ApplicationBuilderExtensions
{
    /// <summary>
    /// Uses monitoring with SignalR integration. The hub at <c>/monitor</c> requires authentication with the scheme in
    /// <see cref="MonitorSignalROptions.AuthenticationScheme"/> (OpenIddict validation by default).
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The application builder.</returns>
    public static IApplicationBuilder UseMonitorSignalR(this IApplicationBuilder app)
    {
        Argument.IsNotNull(app);

        var options = app.ApplicationServices.GetRequiredService<IOptions<MonitorSignalROptions>>().Value;

        return app.UseEndpoints(endpoints =>
        {
            var hub = endpoints.MapHub<MonitorHub>(
                "/monitor",
                dispatcher => dispatcher.CloseOnAuthenticationExpiration = options.CloseOnAuthenticationExpiration);

            if (string.IsNullOrEmpty(options.AuthenticationScheme))
                hub.RequireAuthorization();
            else
                hub.RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = options.AuthenticationScheme });
        });
    }
}
