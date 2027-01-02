using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using ISynergy.Framework.Notifications;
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
/// The Apple Push Notification service, with a key instead of a certificate.
/// </summary>
internal sealed class ApplePushChannel : INotificationPushChannel
{
    /// <summary>Apple wants a new token between every 20 and 60 minutes.</summary>
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(45);

    private readonly ApplePushOptions _options;
    private readonly PushSender _sender;
    private readonly TimeProvider _clock;
    private readonly ILogger<ApplePushChannel> _logger;
    private readonly PushToken _token;
    private readonly ECDsa? _key;

    /// <summary>Reads the key. Settings that cannot be read turn the service off; the rest goes on.</summary>
    public ApplePushChannel(NotificationPushOptions options, PushSender sender, TimeProvider clock, ILogger<ApplePushChannel> logger)
    {
        _options = options.Apple;
        _sender = sender;
        _clock = clock;
        _logger = logger;
        _token = new PushToken(clock, CreateTokenAsync);

        if (!NotificationPushOptions.IsSet(_options.PrivateKey))
            return;

        try
        {
            var key = ECDsa.Create();
            key.ImportFromPem(_options.PrivateKey);
            _key = key;
        }
        catch (Exception exception) when (exception is ArgumentException or CryptographicException)
        {
            // The exception can quote the secret, so only its kind is logged.
            logger.LogError("The key of Apple cannot be read ({Reason}); notifications to closed Apple applications are off", exception.GetType().Name);
        }
    }

    /// <inheritdoc />
    public NotificationPushServices Service => NotificationPushServices.Apple;

    /// <inheritdoc />
    public bool CanReach(string application) =>
        _key is not null
        && !string.IsNullOrWhiteSpace(_options.TeamId)
        && !string.IsNullOrWhiteSpace(_options.KeyId)
        && _options.BundleIds.TryGetValue(application, out var bundleId)
        && !string.IsNullOrWhiteSpace(bundleId);

    /// <inheritdoc />
    public bool IsValid(NotificationAddress address) =>
        address.Value.Length is >= 64 and <= 200 && address.Value.All(char.IsAsciiHexDigit);

    /// <inheritdoc />
    public async Task<PushResults> SendAsync(NotificationDevice device, PushContent content, CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["aps"] = new JsonObject
            {
                ["alert"] = new JsonObject { ["title"] = content.Title, ["body"] = content.Body },
                ["sound"] = "default"
            },
            [NotificationTags.IdentifierField] = content.NotificationId.ToString("D")
        }.ToJsonString();

        while (true)
        {
            var token = await _token.GetAsync(cancellationToken).ConfigureAwait(false);
            using var response = await _sender.SendAsync(() => CreateRequest(device, content, body, token), cancellationToken).ConfigureAwait(false);

            if (response is null)
                return PushResults.Failed;

            if (response.IsSuccessStatusCode)
                return PushResults.Accepted;

            var reason = await ReadReasonAsync(response, cancellationToken).ConfigureAwait(false);

            // Removed from the device, or made by a build for the other environment or another application.
            if (response.StatusCode == HttpStatusCode.Gone || reason is "BadDeviceToken" or "DeviceTokenNotForTopic" or "Unregistered")
                return PushResults.Gone;

            if (reason == "ExpiredProviderToken" && _token.Refuse())
                continue;

            _logger.LogWarning("Apple refused a notification with status {Status} ({Reason})", (int)response.StatusCode, reason);
            return PushResults.Failed;
        }
    }

    private HttpRequestMessage CreateRequest(NotificationDevice device, PushContent content, string body, string token)
    {
        var host = _options.UseSandbox ? "api.sandbox.push.apple.com" : "api.push.apple.com";
        var request = new HttpRequestMessage(HttpMethod.Post, $"https://{host}/3/device/{device.Address}")
        {
            // Apple answers over HTTP/2 only.
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrHigher,
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("bearer", token);
        request.Headers.Add("apns-topic", _options.BundleIds[device.Application]);
        request.Headers.Add("apns-push-type", "alert");
        request.Headers.Add("apns-priority", "10");
        request.Headers.Add("apns-collapse-id", content.Tag);
        request.Headers.Add("apns-expiration", (_clock.GetUtcNow() + content.TimeToLive).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        return request;
    }

    private static async Task<string?> ReadReasonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false))?["reason"]?.GetValue<string>();
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private Task<(string Token, TimeSpan Lifetime)> CreateTokenAsync(CancellationToken cancellationToken)
    {
        var claims = new JsonObject { ["iss"] = _options.TeamId, ["iat"] = _clock.GetUtcNow().ToUnixTimeSeconds() };
        return Task.FromResult((JsonWebToken.Create(_key!, claims, _options.KeyId), TokenLifetime));
    }
}
