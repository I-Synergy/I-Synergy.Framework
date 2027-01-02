using Microsoft.Extensions.Logging;
using System.Net;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Sends requests to the push services, and repeats a request that a service could not handle at that moment.
/// </summary>
internal sealed class PushSender(IHttpClientFactory factory, TimeProvider clock, ILogger<PushSender> logger)
{
    /// <summary>The name of the HTTP client. It follows no redirects.</summary>
    public const string HttpClientName = "ISynergy.Framework.Notifications.Push";

    private const int Attempts = 3;

    private static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(30);

    /// <summary>Sends a request and returns the last answer, or <see langword="null"/> when there was none.</summary>
    /// <param name="createRequest">Makes the request; a request can be sent only once.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public async Task<HttpResponseMessage?> SendAsync(Func<HttpRequestMessage> createRequest, CancellationToken cancellationToken)
    {
        var attempt = 0;

        while (true)
        {
            attempt++;
            HttpResponseMessage? response = null;

            try
            {
                using var request = createRequest();
                response = await factory.CreateClient(HttpClientName).SendAsync(request, cancellationToken).ConfigureAwait(false);

                if (!IsTemporary(response.StatusCode) || attempt == Attempts)
                    return response;
            }
            catch (Exception exception) when (exception is HttpRequestException || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                if (attempt == Attempts)
                {
                    logger.LogWarning(exception, "A push service could not be reached");
                    return null;
                }
            }

            var pause = GetPause(response, attempt);
            response?.Dispose();
            await Task.Delay(pause, clock, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool IsTemporary(HttpStatusCode status) => status == HttpStatusCode.TooManyRequests || (int)status >= 500;

    private TimeSpan GetPause(HttpResponseMessage? response, int attempt)
    {
        var asked = response?.Headers.RetryAfter is { } retryAfter
            ? retryAfter.Delta ?? retryAfter.Date - clock.GetUtcNow()
            : null;

        var pause = asked ?? TimeSpan.FromSeconds(attempt * attempt);
        return TimeSpan.FromTicks(Math.Clamp(pause.Ticks, 0, LongestPause.Ticks));
    }
}
