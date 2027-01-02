using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Firebase Cloud Messaging, over its HTTP v1 interface.
/// </summary>
internal sealed class GooglePushChannel : INotificationPushChannel
{
    /// <summary>The channel that the application makes on Android, and the name of the small picture in its package.</summary>
    private const string AndroidName = "isynergy_notifications";

    private const string TokenAddress = "https://oauth2.googleapis.com/token";
    private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";

    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(1);

    private readonly PushSender _sender;
    private readonly TimeProvider _clock;
    private readonly ILogger<GooglePushChannel> _logger;
    private readonly PushToken _token;
    private readonly string? _projectId;
    private readonly string? _account;
    private readonly RSA? _key;

    /// <summary>Reads the service account. Settings that cannot be read turn the service off; the rest goes on.</summary>
    public GooglePushChannel(NotificationPushOptions options, PushSender sender, TimeProvider clock, ILogger<GooglePushChannel> logger)
    {
        _sender = sender;
        _clock = clock;
        _logger = logger;
        _token = new PushToken(clock, FetchTokenAsync);

        if (string.IsNullOrWhiteSpace(options.Google.ServiceAccount))
            return;

        try
        {
            using var document = JsonDocument.Parse(options.Google.ServiceAccount);
            var key = RSA.Create();
            key.ImportFromPem(document.RootElement.GetProperty("private_key").GetString());

            _projectId = document.RootElement.GetProperty("project_id").GetString();
            _account = document.RootElement.GetProperty("client_email").GetString();
            _key = key;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException or CryptographicException)
        {
            // The exception can quote the secret, so only its kind is logged.
            logger.LogError("The service account of Google cannot be read ({Reason}); notifications to closed Android applications are off", exception.GetType().Name);
        }
    }

    /// <inheritdoc />
    public NotificationPushServices Service => NotificationPushServices.Google;

    /// <inheritdoc />
    public bool CanReach(string application) => _key is not null && _projectId is not null;

    /// <inheritdoc />
    public bool IsValid(NotificationAddress address) =>
        address.Value.Length is >= 20 and <= 2048 && address.Value.All(character => char.IsAsciiLetterOrDigit(character) || character is ':' or '-' or '_');

    /// <inheritdoc />
    public async Task<PushResults> SendAsync(NotificationDevice device, PushContent content, CancellationToken cancellationToken)
    {
        var body = CreateBody(device.Address, content).ToJsonString();

        while (true)
        {
            var token = await _token.GetAsync(cancellationToken).ConfigureAwait(false);
            using var response = await _sender.SendAsync(() => CreateRequest(body, token), cancellationToken).ConfigureAwait(false);

            if (response is null)
                return PushResults.Failed;

            if (response.IsSuccessStatusCode)
                return PushResults.Accepted;

            if (response.StatusCode == HttpStatusCode.Unauthorized && _token.Refuse())
                continue;

            var error = await ReadErrorAsync(response, cancellationToken).ConfigureAwait(false);

            // Removed from the device, or registered by an application of another project.
            if (error is "UNREGISTERED" or "SENDER_ID_MISMATCH")
                return PushResults.Gone;

            _logger.LogWarning("Google refused a notification with status {Status} ({Error})", (int)response.StatusCode, error);
            return PushResults.Failed;
        }
    }

    private static JsonObject CreateBody(string address, PushContent content) => new()
    {
        ["message"] = new JsonObject
        {
            ["token"] = address,
            ["notification"] = new JsonObject { ["title"] = content.Title, ["body"] = content.Body },
            ["data"] = new JsonObject { ["notificationId"] = content.NotificationId.ToString("D") },
            ["android"] = new JsonObject
            {
                ["priority"] = "HIGH",
                ["ttl"] = string.Create(CultureInfo.InvariantCulture, $"{(long)content.TimeToLive.TotalSeconds}s"),
                ["notification"] = new JsonObject { ["channel_id"] = AndroidName, ["icon"] = AndroidName, ["tag"] = content.Tag }
            }
        }
    };

    private HttpRequestMessage CreateRequest(string body, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"https://fcm.googleapis.com/v1/projects/{_projectId}/messages:send")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    /// <summary>Gets the code of Google's messaging service from an answer, or else the general one.</summary>
    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var error = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false))?["error"];
            var specific = error?["details"]?.AsArray().Select(detail => detail?["errorCode"]?.GetValue<string>()).FirstOrDefault(code => code is not null);
            return specific ?? error?["status"]?.GetValue<string>();
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private async Task<(string Token, TimeSpan Lifetime)> FetchTokenAsync(CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var assertion = JsonWebToken.Create(_key!, new JsonObject
        {
            ["iss"] = _account,
            ["scope"] = Scope,
            ["aud"] = TokenAddress,
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = (now + TokenLifetime).ToUnixTimeSeconds()
        });

        using var response = await _sender.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, TokenAddress)
            {
                Content = new FormUrlEncodedContent(
                [
                    new("grant_type", "urn:ietf:params:oauth:grant-type:jwt-bearer"),
                    new("assertion", assertion)
                ])
            },
            cancellationToken).ConfigureAwait(false);

        return await PushTokenResponse.ReadAsync(response, "Google", cancellationToken).ConfigureAwait(false);
    }
}
