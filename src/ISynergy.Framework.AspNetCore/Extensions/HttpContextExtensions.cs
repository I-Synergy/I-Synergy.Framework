using ISynergy.Framework.Core.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.AspNetCore.Extensions;

/// <summary>
/// Class HttpContextExtensions.
/// </summary>
public static class HttpContextExtensions
{
    /// <summary>
    /// Sends the proxied HTTP request asynchronous.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="responseMessage">The response message.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>Task.</returns>
    public static Task SendProxiedHttpRequestAsync(this HttpContext context, HttpResponseMessage responseMessage, ILogger? logger = null)
    {
        var response = context.Response;

        response.StatusCode = (int)responseMessage.StatusCode;

        // Hop-by-hop headers describe the connection to the upstream server, not the response to this client.
        var connectionHeaders = HopByHopHeaders.NamedBy(responseMessage.Headers.Connection);

        foreach (var header in responseMessage.Headers.EnsureNotNull().Where(h => !HopByHopHeaders.Contains(h.Key) && !connectionHeaders.Contains(h.Key)))
            response.Headers[header.Key] = header.Value.ToArray();

        foreach (var header in responseMessage.Content.Headers.EnsureNotNull().Where(h => !HopByHopHeaders.Contains(h.Key) && !connectionHeaders.Contains(h.Key)))
            response.Headers[header.Key] = header.Value.ToArray();

        response.Headers.Remove("transfer-encoding");

        return responseMessage.Content.CopyToAsync(response.Body, context.RequestAborted);
    }
}
