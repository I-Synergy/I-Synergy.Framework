namespace ISynergy.Framework.AspNetCore.Extensions;

/// <summary>
/// The headers that apply to one connection only (RFC 9110, section 7.6.1). A proxy must not forward them.
/// </summary>
internal static class HopByHopHeaders
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "Connection",
        "Keep-Alive",
        "Proxy-Authenticate",
        "Proxy-Authorization",
        "Proxy-Connection",
        "TE",
        "Trailer",
        "Transfer-Encoding",
        "Upgrade",
    };

    /// <summary>
    /// Determines whether a header is hop-by-hop.
    /// </summary>
    /// <param name="name">The header name.</param>
    /// <returns><c>true</c> if the header must not be forwarded; otherwise, <c>false</c>.</returns>
    public static bool Contains(string name) => Names.Contains(name);

    /// <summary>
    /// Returns the header names that a <c>Connection</c> header nominates as hop-by-hop.
    /// </summary>
    /// <param name="connectionValues">The values of the <c>Connection</c> header, each a comma-separated list.</param>
    /// <returns>The nominated names, compared case-insensitively.</returns>
    public static HashSet<string> NamedBy(IEnumerable<string?> connectionValues) =>
        connectionValues
            .SelectMany(value => (value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
