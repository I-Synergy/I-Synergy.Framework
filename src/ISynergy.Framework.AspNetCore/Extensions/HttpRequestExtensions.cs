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
        foreach (var header in _relayHeaders)
        {
            if (httpRequest.Headers.ContainsKey(header))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Creates the proxy HTTP request.
    /// </summary>
    /// <param name="_self">The self.</param>
    /// <param name="uri">The URI.</param>
    /// <returns>HttpRequestMessage.</returns>
    public static HttpRequestMessage CreateProxyHttpRequest(this HttpContext _self, Uri uri)
    {
        var result = new HttpRequestMessage();
        var request = _self.Request;
        var requestMethod = _self.Request.Method;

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
            CopyProxyHeader(result, header);

        result.Headers.Host = uri.Authority;
        result.RequestUri = uri;
        result.Method = new HttpMethod(request.Method);

        return result;
    }

    /// <summary>
    /// Copies one incoming header to the proxied request. A header the request headers reject is copied to its content instead.
    /// </summary>
    private static void CopyProxyHeader(HttpRequestMessage result, KeyValuePair<string, StringValues> header)
    {
        if (HopByHopHeaders.Contains(header.Key))
            return;

        if (!result.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()) && result.Content is not null)
        {
            result.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
        }
    }
}
