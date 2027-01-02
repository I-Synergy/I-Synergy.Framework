using ISynergy.Framework.AspNetCore.Monitoring.Options;
using ISynergy.Framework.Core.Validation;
using Microsoft.AspNetCore.Builder;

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

        return app.UseEndpoints(endpoints => endpoints.MapMonitorSignalR());
    }
}
