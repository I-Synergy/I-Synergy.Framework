using ISynergy.Framework.UI.Abstractions.Services;
using Microsoft.AspNetCore.Components;
using System.Net;

namespace ISynergy.Framework.UI.Services;

public class StaticAssetService : IStaticAssetService
{
    private readonly HttpClient _httpClient;
    private readonly ICacheStorageService? _cacheStorageAccessor;

    /// <summary>
    /// Initializes a new instance of the <see cref="StaticAssetService"/> class.
    /// </summary>
    /// <param name="httpClient">The client used to download assets.</param>
    /// <param name="navigationManager">The navigation manager that supplies the application base address.</param>
    /// <param name="cacheStorageAccessor">The optional cache. Without a cache every request downloads the asset.</param>
    public StaticAssetService(HttpClient httpClient, NavigationManager navigationManager, ICacheStorageService? cacheStorageAccessor = null)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress ??= new Uri(navigationManager.BaseUri);
        _cacheStorageAccessor = cacheStorageAccessor;
    }

    public async Task<string?> GetAsync(string assetUrl, bool useCache = true)
    {
        string? result = null;

        if (!IsAllowedAssetUrl(assetUrl, _httpClient.BaseAddress))
            throw new ArgumentException(
                $"Asset URL '{assetUrl}' is not allowed. Only relative paths and URLs matching the application base address are permitted.",
                nameof(assetUrl));

        var message = CreateMessage(assetUrl);

        var cache = useCache ? _cacheStorageAccessor : null;

        if (cache is not null)
        {
            // Get the result from the cache
            result = await cache.GetAsync(message);
        }

        if (string.IsNullOrEmpty(result))
        {
            //It not in the cache (or cache not used), download the asset
            var response = await _httpClient.SendAsync(message);

            // If successful, store the response in the cache and get the result
            if (response.IsSuccessStatusCode)
            {
                if (cache is not null)
                {
                    // Store the response in the cache and get the result
                    result = await cache.PutAndGetAsync(message, response);
                }
                else
                {
                    result = await response.Content.ReadAsStringAsync();
                }
            }
            else
            {
                result = string.Empty;
            }
        }

        return result;
    }

    private static HttpRequestMessage CreateMessage(string url) => new(HttpMethod.Get, url);

    /// <summary>
    /// Determines whether the asset URL is safe to request, guarding against Server-Side Request Forgery (SSRF).
    /// </summary>
    /// <param name="url">The asset URL to validate.</param>
    /// <param name="baseAddress">The application base address; absolute URLs must match this host.</param>
    /// <returns><c>true</c> if the URL is a safe relative path or an absolute URL pointing to the same host as the application; otherwise <c>false</c>.</returns>
    internal static bool IsAllowedAssetUrl(string url, Uri? baseAddress)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        // Fail closed: a backslash is never valid in an asset path. HttpClient treats it as a slash for
        // http(s), and whether a URL with a leading backslash parses as absolute depends on the platform,
        // so this check must not rely on the URI parser.
        if (url.Contains('\\'))
            return false;

        // Reject scheme-relative URLs (e.g. "//evil.example/path"), which resolve against their own host.
        if (url.StartsWith("//", StringComparison.Ordinal))
            return false;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var absoluteUri))
            return IsAllowedRelativeUrl(url, baseAddress);

        return IsAllowedAbsoluteUrl(absoluteUri, baseAddress);
    }

    /// <summary>
    /// A relative URL is only safe when it stays on the application's origin once it is resolved.
    /// </summary>
    private static bool IsAllowedRelativeUrl(string url, Uri? baseAddress)
    {
        if (baseAddress is null)
            return true;

        return Uri.TryCreate(baseAddress, url, out var resolvedUri) && IsSameOrigin(resolvedUri, baseAddress);
    }

    /// <summary>
    /// An absolute URL must use http or https, must not address a local host, and must match the application's own host/port.
    /// </summary>
    private static bool IsAllowedAbsoluteUrl(Uri absoluteUri, Uri? baseAddress)
    {
        // Only allow http/https schemes.
        if (absoluteUri.Scheme != Uri.UriSchemeHttp && absoluteUri.Scheme != Uri.UriSchemeHttps)
            return false;

        if (IsBlockedHost(absoluteUri))
            return false;

        // If an absolute URL is supplied, it must match the application's own host/port.
        if (baseAddress is not null)
            return IsSameOrigin(absoluteUri, baseAddress);

        return true;
    }

    /// <summary>
    /// Detects loopback and private addresses, and the name localhost, to prevent SSRF against internal services.
    /// </summary>
    private static bool IsBlockedHost(Uri absoluteUri)
    {
        if (absoluteUri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6)
            return IPAddress.TryParse(absoluteUri.Host, out var ip) && (IPAddress.IsLoopback(ip) || IsPrivateAddress(ip));

        return absoluteUri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSameOrigin(Uri uri, Uri baseAddress) =>
        string.Equals(uri.Host, baseAddress.Host, StringComparison.OrdinalIgnoreCase)
        && uri.Port == baseAddress.Port;

    private static bool IsPrivateAddress(IPAddress address)
    {
        // IPv4 private ranges: 10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16, 169.254.0.0/16
        var bytes = address.GetAddressBytes();

        if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return bytes[0] == 10
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 192 && bytes[1] == 168)
                || (bytes[0] == 169 && bytes[1] == 254);
        }

        // IPv6 link-local: fe80::/10
        if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            return bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80;

        return false;
    }
}
