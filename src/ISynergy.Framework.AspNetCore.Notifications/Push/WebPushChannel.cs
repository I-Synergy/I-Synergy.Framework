using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.Extensions.Logging;
using System.Buffers.Text;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// Web Push (RFC 8030), which every browser supports with a push service of its own maker.
/// </summary>
internal sealed class WebPushChannel(NotificationPushOptions options, IWebPushKeyStore keys, PushSender sender, TimeProvider clock, ILogger<WebPushChannel> logger) : INotificationPushChannel
{
    /// <summary>The standard allows at most a day.</summary>
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(12);

    /// <inheritdoc />
    public NotificationPushServices Service => NotificationPushServices.Web;

    /// <inheritdoc />
    public bool CanReach(string application) =>
        Uri.TryCreate(options.Web.Contact, UriKind.Absolute, out var contact) && (contact.Scheme == Uri.UriSchemeHttps || contact.Scheme == Uri.UriSchemeMailto);

    /// <inheritdoc />
    public bool IsValid(NotificationAddress address) =>
        PushHosts.Contains(options.Web.AllowedHosts, address.Value)
        && Decode(address.PublicKey) is { } publicKey
        && WebPushEncryption.IsPublicKey(publicKey)
        && Decode(address.Secret) is { Length: WebPushEncryption.SecretLength };

    /// <inheritdoc />
    public async Task<PushResults> SendAsync(NotificationDevice device, PushContent content, CancellationToken cancellationToken)
    {
        if (Decode(device.PublicKey) is not { } publicKey || Decode(device.Secret) is not { } secret)
            return PushResults.Gone;

        var key = await keys.GetAsync(cancellationToken).ConfigureAwait(false);
        var message = new JsonObject
        {
            ["id"] = content.NotificationId.ToString("D"),
            ["title"] = content.Title,
            ["body"] = content.Body,
            ["language"] = content.Language
        };
        var body = WebPushEncryption.Encrypt(Encoding.UTF8.GetBytes(message.ToJsonString()), publicKey, secret);

        using var response = await sender.SendAsync(() => CreateRequest(device.Address, content, body, key), cancellationToken).ConfigureAwait(false);

        if (response is null)
            return PushResults.Failed;

        if (response.IsSuccessStatusCode)
            return PushResults.Accepted;

        if (response.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
            return PushResults.Gone;

        logger.LogWarning("The push service {Host} refused a notification with status {Status}", new Uri(device.Address).Host, (int)response.StatusCode);
        return PushResults.Failed;
    }

    private HttpRequestMessage CreateRequest(string address, PushContent content, byte[] body, WebPushKey key)
    {
        var token = JsonWebToken.Create(key.Key, new JsonObject
        {
            ["aud"] = new Uri(address).GetLeftPart(UriPartial.Authority),
            ["exp"] = (clock.GetUtcNow() + TokenLifetime).ToUnixTimeSeconds(),
            ["sub"] = options.Web.Contact
        });

        var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        request.Content.Headers.ContentEncoding.Add("aes128gcm");
        request.Headers.TryAddWithoutValidation("Authorization", $"vapid t={token}, k={key.PublicKey}");
        request.Headers.Add("TTL", ((long)content.TimeToLive.TotalSeconds).ToString(CultureInfo.InvariantCulture));
        request.Headers.Add("Urgency", "high");

        // The identifier of 32 characters is exactly the longest topic.
        request.Headers.Add("Topic", content.Tag);
        return request;
    }

    private static byte[]? Decode(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 128)
            return null;

        try
        {
            return Base64Url.DecodeFromChars(value);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
