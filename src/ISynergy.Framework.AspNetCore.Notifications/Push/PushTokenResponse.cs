using System.Text.Json;
using System.Text.Json.Nodes;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Reads the answer of a service that gives out tokens (OAuth 2.0).
/// </summary>
internal static class PushTokenResponse
{
    /// <summary>A token is renewed this long before it expires.</summary>
    private static readonly TimeSpan Margin = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan DefaultLifetime = TimeSpan.FromHours(1);

    /// <summary>Gets the token and how long it can be used.</summary>
    /// <exception cref="HttpRequestException">The service gave no token.</exception>
    public static async Task<(string Token, TimeSpan Lifetime)> ReadAsync(HttpResponseMessage? response, string service, CancellationToken cancellationToken)
    {
        if (response is null)
            throw new HttpRequestException($"{service} gave no access token, because it could not be reached.");

        // The body of a refusal is left out: it can repeat what was sent.
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"{service} gave no access token; it answered with status {(int)response.StatusCode}. Check the keys of the push service.", null, response.StatusCode);

        try
        {
            var answer = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
            var token = answer?["access_token"]?.GetValue<string>();

            if (string.IsNullOrEmpty(token))
                throw new HttpRequestException($"{service} answered without an access token.");

            // Some services send the number as text.
            var lifetime = int.TryParse(answer?["expires_in"]?.ToString(), out var seconds) ? TimeSpan.FromSeconds(seconds) : DefaultLifetime;
            return (token, lifetime > Margin * 2 ? lifetime - Margin : lifetime / 2);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new HttpRequestException($"{service} gave an answer that cannot be read.");
        }
    }
}
