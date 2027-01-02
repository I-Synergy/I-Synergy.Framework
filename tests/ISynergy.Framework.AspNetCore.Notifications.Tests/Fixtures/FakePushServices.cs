using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;

/// <summary>Plays the push services: it keeps every request and answers what a test wants.</summary>
internal sealed class FakePushServices : HttpMessageHandler
{
    public ConcurrentQueue<Received> Requests { get; } = new();

    public IEnumerable<Received> Notifications => Requests.Where(request => !IsTokenRequest(request.Address));

    public Func<Received, HttpResponseMessage> Answer { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.OK);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var received = new Received(
            request.RequestUri!,
            request.Headers.Concat(request.Content!.Headers).ToDictionary(header => header.Key, header => string.Join(",", header.Value), StringComparer.OrdinalIgnoreCase),
            await request.Content.ReadAsByteArrayAsync(cancellationToken));
        Requests.Enqueue(received);

        return IsTokenRequest(received.Address)
            ? CreateJson(HttpStatusCode.OK, $$"""{"access_token":"token-{{Requests.Count}}","expires_in":3600}""")
            : Answer(received);
    }

    public static HttpResponseMessage CreateJson(HttpStatusCode status, string json) => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static bool IsTokenRequest(Uri address) => address.Host is "oauth2.googleapis.com" or "login.live.com";

    internal sealed record Received(Uri Address, IReadOnlyDictionary<string, string> Headers, byte[] Body)
    {
        public string Text => Encoding.UTF8.GetString(Body);
    }
}
