using ISynergy.Framework.AspNetCore.Globalization.Options;
using ISynergy.Framework.Core.Validation;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.AspNetCore.Globalization.Providers;

/// <summary>
/// Class RouteDataRequestCultureProvider.
/// Implements the <see cref="RequestCultureProvider" />
/// </summary>
/// <seealso cref="RequestCultureProvider" />
public class RouteDataRequestCultureProvider : RequestCultureProvider
{
    private readonly GlobalizationOptions _options;

    /// <summary>
    /// Constructor that takes RequestLocalizationOptions to access supported cultures
    /// </summary>
    /// <param name="options">The localization options containing supported cultures</param>
    public RouteDataRequestCultureProvider(IOptions<GlobalizationOptions> options)
    {
        Argument.IsNotNull(options);

        _options = options.Value;
    }

    /// <summary>
    /// Determines the provider culture result from the first path segment.
    /// </summary>
    /// <remarks>
    /// Returns <c>null</c> when the path does not start with a supported culture. A result is never
    /// substituted with the default culture here: the default is applied by the request localization
    /// middleware, and a <c>null</c> result lets the next provider (query string, cookie or Accept-Language)
    /// decide the culture.
    /// </remarks>
    /// <param name="httpContext">The HTTP context.</param>
    /// <returns>Task&lt;ProviderCultureResult&gt;, or <c>null</c> when no supported culture is in the path.</returns>
    /// <exception cref="ArgumentNullException">httpContext</exception>
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        Argument.IsNotNull(httpContext);

        // Split the path and get the first segment (an empty or root path has none)
        var segments = (httpContext.Request.Path.Value ?? string.Empty)
            .Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length == 0 || _options.SupportedCultures is null)
            return Task.FromResult<ProviderCultureResult?>(null);

        // Get the culture from the first segment and check that it is supported
        var culture = segments[0];

        if (!_options.SupportedCultures.Contains(culture, StringComparer.OrdinalIgnoreCase))
            return Task.FromResult<ProviderCultureResult?>(null);

        return Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(culture, culture));
    }
}
