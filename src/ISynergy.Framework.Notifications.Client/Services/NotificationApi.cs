using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Options;
using ISynergy.Framework.Notifications.Models;
using ISynergy.Framework.Notifications.Serialization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;

namespace ISynergy.Framework.Notifications.Client.Services;

/// <summary>
/// Calls the notification server over HTTP.
/// </summary>
internal sealed class NotificationApi(IHttpClientFactory factory, NotificationClientOptions options) : INotificationApi
{
    /// <summary>The name of the HTTP client, for an application that wants to configure it.</summary>
    public const string HttpClientName = "ISynergy.Framework.Notifications";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <inheritdoc />
    public Task<NotificationList> GetPublicAsync(string? version, CancellationToken cancellationToken)
    {
        var address = CreateAddress(NotificationRoutes.Public);

        if (version is not null)
            address += $"&v={Uri.EscapeDataString(version)}";

        return GetAsync(address, null, NotificationJsonContext.Default.NotificationList, cancellationToken);
    }

    /// <inheritdoc />
    public Task<PersonalNotificationList> GetPersonalAsync(string accessToken, CancellationToken cancellationToken) =>
        GetAsync(CreateAddress(NotificationRoutes.Personal), accessToken, NotificationJsonContext.Default.PersonalNotificationList, cancellationToken);

    /// <inheritdoc />
    public async Task ConfirmAsync(Guid notificationId, string? accessToken, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(
            HttpMethod.Post,
            CreateAddress($"{NotificationRoutes.ConfirmPrefix}{notificationId:D}{NotificationRoutes.ConfirmSuffix}"),
            accessToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);

        // A notification that is gone needs no confirmation any more.
        if (response.StatusCode != HttpStatusCode.NotFound)
            response.EnsureSuccessStatusCode();
    }

    private async Task<T> GetAsync<T>(string address, string? accessToken, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, address, accessToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync(typeInfo, cancellationToken).ConfigureAwait(false)
            ?? throw new HttpRequestException("The notification server answered without a list.");
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        return await factory.CreateClient(HttpClientName).SendAsync(request, timeout.Token).ConfigureAwait(false);
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string address, string? accessToken)
    {
        var request = new HttpRequestMessage(method, address);

        if (accessToken is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return request;
    }

    private string CreateAddress(string route) =>
        $"{options.Server.TrimEnd('/')}{route}?{NotificationRoutes.ApplicationParameter}={Uri.EscapeDataString(options.Application)}";
}
