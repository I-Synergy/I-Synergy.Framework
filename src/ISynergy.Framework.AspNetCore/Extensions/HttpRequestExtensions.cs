using ISynergy.Framework.Core.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using System.Net;


namespace ISynergy.Framework.AspNetCore.Extensions;

/// <summary>
/// Class HttpRequestExtensions.
/// </summary>
public static class HttpRequestExtensions
{
    // Headers that a reverse proxy, load balancer or gateway adds when it relays a request.
    private static readonly string[] _relayHeaders =
    [
        "Forwarded",
        "Via",
        "X-Forwarded-For",
        "X-Forwarded-Host",
        "X-Forwarded-Proto",
        "X-Forwarded-Port",
        "X-Real-IP",
    ];

    /// <summary>
    /// Determines whether the specified HTTP request is local.
    /// </summary>
    /// <remarks>
    /// A request that carries a forwarding header (<c>Forwarded</c>, <c>Via</c>, <c>X-Forwarded-*</c>, <c>X-Real-IP</c>)
    /// was relayed, so it is not local, even when a proxy on the same host made the connection from a loopback or local address.
    /// The check fails closed: a relayed request is never local. It cannot detect a proxy that adds no forwarding header,
    /// or a forwarded-headers configuration that replaces the remote address with a local one and removes the headers.
    /// A request with no addresses and no forwarding header (in-memory test servers, unix sockets) is local.
    /// </remarks>
    /// <param name="httpRequest">The HTTP request.</param>
    /// <returns><c>true</c> if the specified HTTP request is local; otherwise, <c>false</c>.</returns>
    public static bool IsLocal(this HttpRequest httpRequest)
    {
        if (WasRelayed(httpRequest))
            return false;

        var connection = httpRequest.HttpContext.Connection;

        // for in memory server or when dealing with default connection info
        if (connection.RemoteIpAddress is null && connection.LocalIpAddress is null)
            return true;

        if (connection.RemoteIpAddress is not null)
        {
            return connection.LocalIpAddress is not null
                ? connection.RemoteIpAddress.Equals(connection.LocalIpAddress)
                : IPAddress.IsLoopback(connection.RemoteIpAddress);
        }

        return false;
    }

    private static bool WasRelayed(HttpRequest httpRequest)
    {
        return _relayHeaders.Any(header => httpRequest.Headers.ContainsKey(header));
    }

    // Credential-like headers. They are stripped from a proxied request unless the caller opts in
    // and the target host is explicitly allowed.
    private static readonly string[] _credentialHeaders =
    [
        "Authorization",
        "Cookie",
        "Proxy-Authorization",
        "X-Api-Key",
    ];

    /// <summary>
    /// Creates the proxy HTTP request.
    /// </summary>
    /// <remarks>
    /// Credential-like headers (<c>Authorization</c>, <c>Cookie</c>, <c>Proxy-Authorization</c>, <c>X-Api-Key</c>)
    /// are not forwarded by default, so a caller's credentials never reach a target the caller does not control.
    /// They are forwarded only when <paramref name="forwardCredentials"/> is <c>true</c> and the host of
    /// <paramref name="uri"/> is listed in <paramref name="credentialAllowedHosts"/> (compared case-insensitively).
    /// The target must also use https, or be a loopback address.
    /// Otherwise they are dropped silently. Hop-by-hop headers, including the headers that the <c>Connection</c>
    /// header of the request names, are never forwarded.
    /// </remarks>
    /// <param name="_self">The self.</param>
    /// <param name="uri">The absolute http or https URI of the target.</param>
    /// <param name="forwardCredentials">When <c>true</c>, credential-like headers are forwarded to an allowed host.</param>
    /// <param name="credentialAllowedHosts">The host names that may receive credential-like headers.</param>
    /// <returns>HttpRequestMessage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="uri"/> is not an absolute http or https URI.</exception>
    public static HttpRequestMessage CreateProxyHttpRequest(
        this HttpContext _self,
        Uri uri,
        bool forwardCredentials = false,
        IEnumerable<string>? credentialAllowedHosts = null) =>
        _self.CreateProxyHttpRequest(uri, forwardCredentials, credentialAllowedHosts, allowCredentialsOverHttp: false);

    /// <summary>
    /// Creates the proxy HTTP request, optionally forwarding credential-like headers over plain http.
    /// </summary>
    /// <param name="_self">The self.</param>
    /// <param name="uri">The absolute http or https URI of the target.</param>
    /// <param name="forwardCredentials">When <c>true</c>, credential-like headers are forwarded to an allowed host.</param>
    /// <param name="credentialAllowedHosts">The host names that may receive credential-like headers.</param>
    /// <param name="allowCredentialsOverHttp">
    /// <c>true</c> to also forward credential-like headers to an allowed host over plain http. Use it only when the
    /// network between the proxy and the target is otherwise protected.
    /// </param>
    /// <returns>HttpRequestMessage.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uri"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="uri"/> is not an absolute http or https URI.</exception>
    public static HttpRequestMessage CreateProxyHttpRequest(
        this HttpContext _self,
        Uri uri,
        bool forwardCredentials,
        IEnumerable<string>? credentialAllowedHosts,
        bool allowCredentialsOverHttp)
    {
        ArgumentNullException.ThrowIfNull(uri);

        if (!uri.IsAbsoluteUri || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("The proxy target must be an absolute http or https URI.", nameof(uri));

        var result = new HttpRequestMessage();
        var request = _self.Request;
        var requestMethod = _self.Request.Method;
        var allowCredentials = forwardCredentials
            && (allowCredentialsOverHttp || uri.Scheme == Uri.UriSchemeHttps || uri.IsLoopback)
            && IsCredentialAllowedHost(uri, credentialAllowedHosts);
        var connectionHeaders = HopByHopHeaders.NamedBy(request.Headers.Connection);

        if (!HttpMethods.IsGet(requestMethod) &&
            !HttpMethods.IsHead(requestMethod) &&
            !HttpMethods.IsDelete(requestMethod) &&
            !HttpMethods.IsTrace(requestMethod))
        {
            var streamContent = new StreamContent(request.Body);
            result.Content = streamContent;
        }

        // Copy the request headers
        foreach (var header in request.Headers.EnsureNotNull())
        {
            if (!connectionHeaders.Contains(header.Key))
                CopyProxyHeader(result, header, allowCredentials);
        }

        result.Headers.Host = uri.Authority;
        result.RequestUri = uri;
        result.Method = new HttpMethod(request.Method);

        return result;
    }

    private static bool IsCredentialAllowedHost(Uri uri, IEnumerable<string>? credentialAllowedHosts)
    {
        if (credentialAllowedHosts is null)
            return false;

        return credentialAllowedHosts.Any(host => string.Equals(host, uri.Host, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Copies one incoming header to the proxied request. A header the request headers reject is copied to its content instead.
    /// </summary>
    private static void CopyProxyHeader(HttpRequestMessage result, KeyValuePair<string, StringValues> header, bool allowCredentials)
    {
        if (HopByHopHeaders.Contains(header.Key))
            return;

        if (!allowCredentials && _credentialHeaders.Contains(header.Key, StringComparer.OrdinalIgnoreCase))
            return;

        if (!result.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()) && result.Content is not null)
        {
            result.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
        }
    }
}
