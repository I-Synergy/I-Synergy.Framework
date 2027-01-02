using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using ISynergy.Framework.Notifications;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;

namespace ISynergy.Framework.AspNetCore.Notifications.Push;

/// <summary>
/// The Windows Push Notification Services, for applications from the Microsoft Store.
/// </summary>
internal sealed class WindowsPushChannel(NotificationPushOptions options, PushSender sender, TimeProvider clock, ILogger<WindowsPushChannel> logger) : INotificationPushChannel
{
    private const string TokenAddress = "https://login.live.com/accesstoken.srf";

    private static readonly string[] Hosts = ["notify.windows.com"];

    private readonly ConcurrentDictionary<string, PushToken> _tokens = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public NotificationPushServices Service => NotificationPushServices.Windows;

    /// <inheritdoc />
    public bool CanReach(string application) =>
        options.Windows.Applications.TryGetValue(application, out var credentials)
        && !string.IsNullOrWhiteSpace(credentials.PackageSid)
        && NotificationPushOptions.IsSet(credentials.ClientSecret);

    /// <inheritdoc />
    public bool IsValid(NotificationAddress address) => PushHosts.Contains(Hosts, address.Value);

    /// <inheritdoc />
    public async Task<PushResults> SendAsync(NotificationDevice device, PushContent content, CancellationToken cancellationToken)
    {
        var tokens = _tokens.GetOrAdd(device.Application, application => new PushToken(clock, stopping => FetchTokenAsync(application, stopping)));
        var body = CreateToast(content);

        while (true)
        {
            var token = await tokens.GetAsync(cancellationToken).ConfigureAwait(false);
            using var response = await sender.SendAsync(() => CreateRequest(device.Address, content, body, token), cancellationToken).ConfigureAwait(false);

            if (response is null)
                return PushResults.Failed;

            if (response.IsSuccessStatusCode)
                return PushResults.Accepted;

            if (response.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
                return PushResults.Gone;

            if (response.StatusCode == HttpStatusCode.Unauthorized && tokens.Refuse())
                continue;

            logger.LogWarning("Windows refused a notification for {Application} with status {Status}", device.Application, (int)response.StatusCode);
            return PushResults.Failed;
        }
    }

    private static string CreateToast(PushContent content) =>
        new XElement("toast",
            new XAttribute("launch", $"notification={content.Tag}"),
            new XElement("visual",
                new XAttribute("lang", content.Language),
                new XElement("binding",
                    new XAttribute("template", "ToastGeneric"),
                    new XElement("text", RemoveControls(content.Title)),
                    new XElement("text", RemoveControls(content.Body)))))
        .ToString(SaveOptions.DisableFormatting);

    /// <summary>Removes characters that XML does not allow.</summary>
    private static string RemoveControls(string text) =>
        string.Concat(text.Where(character => !char.IsControl(character) || character is '\n' or '\t'));

    private static HttpRequestMessage CreateRequest(string address, PushContent content, string body, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = new StringContent(body, Encoding.UTF8, "text/xml") };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-WNS-Type", "wns/toast");
        request.Headers.Add("X-WNS-Tag", NotificationTags.ForWindows(content.NotificationId));
        request.Headers.Add("X-WNS-TTL", ((long)content.TimeToLive.TotalSeconds).ToString(CultureInfo.InvariantCulture));
        return request;
    }

    private async Task<(string Token, TimeSpan Lifetime)> FetchTokenAsync(string application, CancellationToken cancellationToken)
    {
        var credentials = options.Windows.Applications[application];
        var packageSid = credentials.PackageSid!.Trim();

        using var response = await sender.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, TokenAddress)
            {
                Content = new FormUrlEncodedContent(
                [
                    new("grant_type", "client_credentials"),
                    new("client_id", packageSid.StartsWith("ms-app://", StringComparison.OrdinalIgnoreCase) ? packageSid : $"ms-app://{packageSid}"),
                    new("client_secret", credentials.ClientSecret),
                    new("scope", "notify.windows.com")
                ])
            },
            cancellationToken).ConfigureAwait(false);

        return await PushTokenResponse.ReadAsync(response, "Microsoft", cancellationToken).ConfigureAwait(false);
    }
}
