using ISynergy.Framework.Core.Validation;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;

namespace ISynergy.Framework.Core.Utilities;

/// <summary>
/// Class NetworkUtility.
/// </summary>
public static class NetworkUtility
{
    /// <summary>
    /// Shared HTTP client reused across calls to avoid socket exhaustion; a pooled
    /// connection lifetime also refreshes DNS.
    /// </summary>
    private static readonly HttpClient HttpClient = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    /// <summary>
    /// Determines whether [is internet connection available].
    /// </summary>
    /// <returns>Task&lt;System.Boolean&gt;.</returns>
    public static async Task<bool> IsInternetConnectionAvailable(CancellationToken cancellationToken = default)
    {
        try
        {
            using var ping = new Ping();

            // Try multiple reliable public DNS resolvers in case one fails: dns.google (8.8.8.8 and 8.8.4.4)
            // and one.one.one.one (1.1.1.1). Hostnames are used so the probe contains no IP literals.
            string[] hosts = { "dns.google", "one.one.one.one" };

            foreach (var host in hosts)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var reply = await ping.SendPingAsync(host, 1000, new byte[32], new PingOptions());
                    if (reply.Status == IPStatus.Success)
                        return true;
                }
                catch (PingException)
                {
                    // The resolver name could not be resolved; try the next one.
                }
            }
            return false;
        }
        catch (OperationCanceledException)
        {
            // The caller cancelled: report it instead of answering "no connection".
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"NetworkUtility.IsInternetConnectionAvailable failed: {ex}");
            return false;
        }
    }

    public static async Task<string> GetInternetIPAddressAsync(CancellationToken cancellationToken = default)
    {
        // Try multiple IP services in case one fails
        string[] ipServices = {
            "https://api.ipify.org",
            "https://icanhazip.com",
            "https://api.my-ip.io/ip"
        };

        foreach (var service in ipServices)
        {
            try
            {
                var response = await HttpClient.GetStringAsync(service, cancellationToken);
                return response.Trim();
            }
            catch (OperationCanceledException)
            {
                // The caller cancelled: stop instead of trying the next service.
                throw;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine($"NetworkUtility.GetInternetIPAddressAsync failed for '{service}': {ex}");
                // Continue to next service
            }
        }

        return "127.0.0.1";
    }

    /// <summary>
    /// Determines whether [is valid ip] [the specified test address].
    /// </summary>
    /// <param name="TestAddress">The test address.</param>
    /// <returns><c>true</c> if [is valid ip] [the specified test address]; otherwise, <c>false</c>.</returns>
    public static bool IsValidIP(string TestAddress)
    {
        return Regex.IsMatch(TestAddress, "^(0[0-7]{10,11}|0(x|X)[0-9a-fA-F]{8}|(\\b4\\d{8}[0-5]\\b|\\b[1-3]?\\d{8}\\d?\\b)|((2[0-5][0-5]|1\\d{2}|[1-9]\\d?)|(0(x|X)[0-9a-fA-F]{2})|(0[0-7]{3}))(\\.((2[0-5][0-5]|1\\d{2}|\\d\\d?)|(0(x|X)[0-9a-fA-F]{2})|(0[0-7]{3}))){3})$", RegexOptions.None, TimeSpan.FromMilliseconds(100));
    }

    /// <summary>
    /// The domain reg ex
    /// </summary>
    private const string DomainRegEx = "^((?!-))(xn--)?[a-z0-9][a-z0-9-_]{0,61}[a-z0-9]{0,1}\\.(xn--)?([a-z0-9]{1,61}|[a-z0-9-]{1,30}\\.[a-z]{2,})$";

    /// <summary>
    /// Determines whether [is valid domain] [the specified string domain].
    /// </summary>
    /// <param name="strDomain">The string domain.</param>
    /// <returns><c>true</c> if [is valid domain] [the specified string domain]; otherwise, <c>false</c>.</returns>
    public static bool IsValidDomain(string strDomain)
    {
        return Regex.IsMatch(strDomain, DomainRegEx, RegexOptions.None, TimeSpan.FromMilliseconds(100));
    }

    /// <summary>
    /// The URL reg ex
    /// </summary>
    private const string URLRegEx = "#([a-z]([a-z]|\\d|\\+|-|\\.)*):(\\/\\/(((([a-z]|\\d|-|\\.|_|~|[\\x00A0-\\xD7FF\\xF900-\\xFDCF\\xFDF0-\\xFFEF])|(%[\\da-f]{2})|[!\\$&'\\(\\)\\*\\+,;=]|:)*@)?((\\[(|(v[\\da-f]{1,}\\.(([a-z]|\\d|-|\\.|_|~)|[!\\$&'\\(\\)\\*\\+,;=]|:)+))\\])|((\\d|[1-9]\\d|1\\d\\d|2[0-4]\\d|25[0-5])\\.(\\d|[1-9]\\d|1\\d\\d|2[0-4]\\d|25[0-5])\\.(\\d|[1-9]\\d|1\\d\\d|2[0-4]\\d|25[0-5])\\.(\\d|[1-9]\\d|1\\d\\d|2[0-4]\\d|25[0-5]))|(([a-z]|\\d|-|\\.|_|~|[\\x00A0-\\xD7FF\\xF900-\\xFDCF\\xFDF0-\\xFFEF])|(%[\\da-f]{2})|[!\\$&'\\(\\)\\*\\+,;=])*)(:\\d*)?)(\\/(([a-z]|\\d|-|\\.|_|~|[\\x00A0-\\xD7FF\\xF900-\\xFDCF\\xFDF0-\\xFFEF])|(%[\\da-f]{2})|[!\\$&'\\(\\)\\*\\+,;=]|:|@)*)*|(\\/((([a-z]|\\d|-|\\.|_|~|[\\x00A0-\\xD7FF\\xF900-\\xFDCF\\xFDF0-\\xFFEF])|(%[\\da-f]{2})|[!\\$&'\\(\\)\\*\\+,;=]|:|@)+(\\/(([a-z]|\\d|-|\\.|_|~|[\\x00A0-\\xD7FF\\xF900-\\xFDCF\\xFDF0-\\xFFEF])|(%[\\da-f]{2})|[!\\$&'\\(\\)\\*\\+,;=]|:|@)*)*)?)|((([a-z]|\\d|-|\\.|_|~|[\\x00A0-\\xD7FF\\xF900-\\xFDCF\\xFDF0-\\xFFEF])|(%[\\da-f]{2})|[!\\$&'\\(\\)\\*\\+,;=]|:|@)+(\\/(([a-z]|\\d|-|\\.|_|~|[\\x00A0-\\xD7FF\\xF900-\\xFDCF\\xFDF0-\\xFFEF])|(%[\\da-f]{2})|[!\\$&'\\(\\)\\*\\+,;=]|:|@)*)*)|((([a-z]|\\d|-|\\.|_|~|[\\x00A0-\\xD7FF\\xF900-\\xFDCF\\xFDF0-\\xFFEF])|(%[\\da-f]{2})|[!\\$&'\\(\\)\\*\\+,;=]|:|@)){0})(\\?((([a-z]|\\d|-|\\.|_|~|[\\x00A0-\\xD7FF\\xF900-\\xFDCF\\xFDF0-\\xFFEF])|(%[\\da-f]{2})|[!\\$&'\\(\\)\\*\\+,;=]|:|@)|[\\xE000-\\xF8FF]|\\/|\\?)*)?(\\#((([a-z]|\\d|-|\\.|_|~|[\\x00A0-\\xD7FF\\xF900-\\xFDCF\\xFDF0-\\xFFEF])|(%[\\da-f]{2})|[!\\$&'\\(\\)\\*\\+,;=]|:|@)|\\/|\\?)*)?#iS";

    /// <summary>
    /// Determines whether [is valid URL] [the specified string URL].
    /// </summary>
    /// <param name="strURL">The string URL.</param>
    /// <returns><c>true</c> if [is valid URL] [the specified string URL]; otherwise, <c>false</c>.</returns>
    public static bool IsValidURL(Uri strURL)
    {
        return Regex.IsMatch(strURL.AbsoluteUri, URLRegEx, RegexOptions.None, TimeSpan.FromMilliseconds(100));
    }

    /// <summary>
    /// The mail reg ex
    /// </summary>
    private const string MailRegEx = "\\w+([-+.']\\w+)*@\\w+([-.]\\w+)*\\.\\w+([-.]\\w+)*";

    /// <summary>
    /// Determines whether [is valid e mail] [the specified string mail address].
    /// </summary>
    /// <param name="emailAddress">The string mail address.</param>
    /// <returns><c>true</c> if [is valid e mail] [the specified string mail address]; otherwise, <c>false</c>.</returns>
    public static bool IsValidEMail(string? emailAddress)
    {
        return Regex.IsMatch(Argument.IsNotNullOrEmpty(emailAddress), MailRegEx, RegexOptions.None, TimeSpan.FromMilliseconds(100));
    }

    /// <summary>
    /// Determines whether [is URL reachable] [the specified URL].
    /// </summary>
    /// <param name="url">The URL.</param>
    /// <param name="method">The method.</param>
    /// <param name="cancellationToken">The cancellation token that can be used by other objects or threads to receive notice of cancellation.</param>
    /// <returns><c>true</c> if [is URL reachable] [the specified URL]; otherwise, <c>false</c>.</returns>
    public static async Task<bool> IsUrlReachableAsync(Uri url, string method = "GET", CancellationToken cancellationToken = default)
    {
        HttpMethod httpMethod;
        try
        {
            httpMethod = new HttpMethod(method);
        }
        catch (FormatException ex)
        {
            throw new ArgumentException("The HTTP method is not a valid token.", nameof(method), ex);
        }

        try
        {
            var request = new HttpRequestMessage(httpMethod, url);
            using var response = await HttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return false;
        }
    }
}