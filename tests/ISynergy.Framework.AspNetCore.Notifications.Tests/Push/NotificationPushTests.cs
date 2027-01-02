using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;
using ISynergy.Framework.Notifications;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using ISynergy.Framework.Notifications.Serialization;
using Microsoft.EntityFrameworkCore;
using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Push;

[TestClass]
public class NotificationPushTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task Settings_TellWhatTheServerCanSend()
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);

        var app = await GetSettingsAsync(server, "app");
        var other = await GetSettingsAsync(server, "other");

        Assert.AreSequenceEqual(
            [NotificationPushServices.Google, NotificationPushServices.Apple, NotificationPushServices.Windows, NotificationPushServices.Web],
            app.Services.ToArray());
        Assert.AreSequenceEqual([NotificationPushServices.Google, NotificationPushServices.Web], other.Services.ToArray());
        Assert.HasCount(65, Base64Url.DecodeFromChars(app.WebPublicKey));
        Assert.AreEqual(app.WebPublicKey, other.WebPublicKey);
    }

    [TestMethod]
    public async Task Settings_WithoutKeys_OfferNothingAndRefuseDevices()
    {
        await using var server = await NotificationServer.StartAsync();
        await using var unreadable = await NotificationServer.StartAsync(configurePush: options =>
        {
            options.Google.ServiceAccount = "@Microsoft.KeyVault(SecretUri=https://example.vault.azure.net/secrets/google)";
            options.Apple.PrivateKey = "not a key";
            options.Windows.Applications["app"] = new() { PackageSid = "S-1", ClientSecret = "@Microsoft.KeyVault(SecretUri=https://x)" };
        });

        foreach (var candidate in new[] { server, unreadable })
        {
            Assert.IsEmpty((await GetSettingsAsync(candidate, "app")).Services);
            Assert.AreEqual(HttpStatusCode.BadRequest, await RegisterAsync(candidate, NotificationPushServices.Google));
        }
    }

    [TestMethod]
    [DataRow(NotificationPushServices.Google)]
    [DataRow(NotificationPushServices.Apple)]
    [DataRow(NotificationPushServices.Windows)]
    [DataRow(NotificationPushServices.Web)]
    public async Task Send_ReachesADeviceOnceAndShowsTheCount(NotificationPushServices service)
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);
        Assert.AreEqual(HttpStatusCode.NoContent, await RegisterAsync(server, service));

        var notificationId = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Application, "app"));
        await UntilAsync(async () => (await server.Manager.GetNotificationsAsync(cancellationToken: TestContext.CancellationToken)).Single().PushedDevices == 1);
        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Application, "other"));
        await Task.Delay(300, TestContext.CancellationToken);

        var request = server.PushServices.Notifications.Single();
        CheckRequest(service, request, notificationId);
    }

    [TestMethod]
    public async Task Send_ToOneUser_ReachesOnlyTheDevicesOfThatUser()
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);
        var userId = await server.AddUserAsync("user@example.com");
        var otherId = await server.AddUserAsync("other@example.com");
        await RegisterAsync(server, NotificationPushServices.Google, "mine", userId);
        await RegisterAsync(server, NotificationPushServices.Google, "other", otherId);
        await RegisterAsync(server, NotificationPushServices.Google, "nobody");

        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.User, userId: userId));
        await UntilAsync(() => Task.FromResult(server.PushServices.Notifications.Any()));
        await Task.Delay(300, TestContext.CancellationToken);

        Assert.Contains("mine", server.PushServices.Notifications.Single().Text);
    }

    [TestMethod]
    public async Task Send_FollowsPlatformVersionAndLanguage()
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);
        await RegisterAsync(server, NotificationPushServices.Google, "old", change: device => device with { Version = "1.0", Language = "nl" });
        await RegisterAsync(server, NotificationPushServices.Google, "new", change: device => device with { Version = "2.0" });
        await RegisterAsync(server, NotificationPushServices.Web, "web", change: device => device with { Version = "1.0" });

        var draft = NotificationServer.CreateDraft(NotificationAudiences.Application, "app");
        draft.Platforms = NotificationPlatforms.Android;
        draft.OlderThanVersion = "2.0";
        draft.Texts["nl"] = new() { Title = "Titel", Body = "Tekst" };
        await server.SendAsync(draft);
        await UntilAsync(() => Task.FromResult(server.PushServices.Notifications.Any()));
        await Task.Delay(300, TestContext.CancellationToken);

        var text = server.PushServices.Notifications.Single().Text;
        Assert.Contains("old", text);
        Assert.Contains("Titel", text);
    }

    [TestMethod]
    [DataRow(NotificationPushServices.Google, 404, """{"error":{"status":"NOT_FOUND","details":[{"errorCode":"UNREGISTERED"}]}}""", true)]
    [DataRow(NotificationPushServices.Google, 400, """{"error":{"status":"INVALID_ARGUMENT"}}""", false)]
    [DataRow(NotificationPushServices.Apple, 410, """{"reason":"Unregistered"}""", true)]
    [DataRow(NotificationPushServices.Apple, 403, """{"reason":"InvalidProviderToken"}""", false)]
    [DataRow(NotificationPushServices.Windows, 410, "", true)]
    [DataRow(NotificationPushServices.Windows, 403, "", false)]
    [DataRow(NotificationPushServices.Web, 410, "", true)]
    [DataRow(NotificationPushServices.Web, 403, "", false)]
    public async Task Send_ForgetsADeviceOnlyWhenItIsGone(NotificationPushServices service, int status, string answer, bool isForgotten)
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);
        server.PushServices.Answer = _ => FakePushServices.CreateJson((HttpStatusCode)status, answer);
        await RegisterAsync(server, service);

        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));
        await UntilAsync(() => Task.FromResult(server.PushServices.Notifications.Any()));

        if (isForgotten)
            await UntilAsync(async () => await CountDevicesAsync(server) == 0);

        await Task.Delay(200, TestContext.CancellationToken);
        Assert.AreEqual(isForgotten ? 0 : 1, await CountDevicesAsync(server));
        Assert.HasCount(1, server.PushServices.Notifications);
    }

    [TestMethod]
    [DataRow("https://localhost/push")]
    [DataRow("https://169.254.169.254/metadata")]
    [DataRow("http://fcm.googleapis.com/fcm/send/1")]
    [DataRow("https://fcm.googleapis.com.example.com/1")]
    [DataRow("https://fcm.googleapis.com@example.com/1")]
    [DataRow("https://fcm.googleapis.com:8443/1")]
    public async Task Register_RefusesAnAddressThatIsNotOfAPushService(string address)
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);

        foreach (var service in new[] { NotificationPushServices.Web, NotificationPushServices.Windows, NotificationPushServices.Google, NotificationPushServices.Apple })
        {
            Assert.AreEqual(
                HttpStatusCode.BadRequest,
                await RegisterAsync(server, service, change: device => device with { Address = device.Address with { Value = address } }));
        }

        Assert.AreEqual(0, await CountDevicesAsync(server));
    }

    [TestMethod]
    public async Task Register_RefusesWhatDoesNotBelongTogether()
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);

        Assert.AreEqual(HttpStatusCode.BadRequest, await RegisterAsync(server, NotificationPushServices.Google, change: device => device with { Platform = NotificationPlatforms.iOS }));
        Assert.AreEqual(HttpStatusCode.BadRequest, await RegisterAsync(server, NotificationPushServices.Google, change: device => device with { Language = "english" }));
        Assert.AreEqual(HttpStatusCode.BadRequest, await RegisterAsync(server, NotificationPushServices.Google, application: "unknown"));
        Assert.AreEqual(HttpStatusCode.BadRequest, await RegisterAsync(server, NotificationPushServices.Web, change: device => device with { Address = device.Address with { Secret = "AAAA" } }));

        using var client = server.CreateClient();
        foreach (var body in new[] { "null", "{}", "nonsense", $$$"""{"deviceId":"{{{Guid.NewGuid()}}}","address":{"service":1,"value":null}}""", new string(' ', 20_000) })
        {
            using var response = await client.PostAsync($"{NotificationRoutes.Devices}?application=app", new StringContent(body, Encoding.UTF8, "application/json"), TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        }

        using var refused = server.CreateClient(token: "expired");
        using var answer = await refused.PostAsJsonAsync($"{NotificationRoutes.Devices}?application=app", CreateDevice(NotificationPushServices.Google, "1"), NotificationJsonContext.Default.NotificationDeviceRegistration, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.Unauthorized, answer.StatusCode);
        Assert.AreEqual(0, await CountDevicesAsync(server));
    }

    [TestMethod]
    public async Task Register_Again_FollowsTheUserAndReplacesAnOlderInstallation()
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);
        var userId = await server.AddUserAsync("user@example.com");
        var deviceId = Guid.NewGuid();

        await RegisterAsync(server, NotificationPushServices.Google, userId: userId, change: device => device with { DeviceId = deviceId });
        Assert.AreEqual(userId, (await GetDevicesAsync(server)).Single().UserId);

        await RegisterAsync(server, NotificationPushServices.Google, change: device => device with { DeviceId = deviceId });
        Assert.IsNull((await GetDevicesAsync(server)).Single().UserId);

        await RegisterAsync(server, NotificationPushServices.Google);
        Assert.AreNotEqual(deviceId, (await GetDevicesAsync(server)).Single().DeviceId);
    }

    [TestMethod]
    public async Task DeletedUser_TakesTheDevicesAlong()
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);
        var userId = await server.AddUserAsync("user@example.com");
        await RegisterAsync(server, NotificationPushServices.Google, userId: userId);

        await server.UseDatabaseAsync(context => context.Users.Where(user => user.Id == userId).ExecuteDeleteAsync(TestContext.CancellationToken));

        Assert.AreEqual(0, await CountDevicesAsync(server));
    }

    [TestMethod]
    public async Task Google_GetsATokenThatTheServiceAccountSigned()
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);
        await RegisterAsync(server, NotificationPushServices.Google);

        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));
        await UntilAsync(() => Task.FromResult(server.PushServices.Notifications.Any()));

        var body = server.PushServices.Requests.Single(request => request.Address.Host == "oauth2.googleapis.com").Text;
        var token = Uri.UnescapeDataString(body.Split('&').Single(part => part.StartsWith("assertion=", StringComparison.Ordinal))["assertion=".Length..]);
        var end = token.LastIndexOf('.');
        var claims = JsonNode.Parse(Base64Url.DecodeFromChars(token.Split('.')[1]))!;

        Assert.AreEqual("sender@test-project.iam.gserviceaccount.com", claims["iss"]!.GetValue<string>());
        Assert.IsTrue(PushKeys.Google.VerifyData(Encoding.ASCII.GetBytes(token[..end]), Base64Url.DecodeFromChars(token.AsSpan(end + 1)), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    private static void CheckRequest(NotificationPushServices service, FakePushServices.Received request, Guid notificationId)
    {
        switch (service)
        {
            case NotificationPushServices.Google:
                Assert.AreEqual("https://fcm.googleapis.com/v1/projects/test-project/messages:send", request.Address.AbsoluteUri);
                Assert.AreEqual("Bearer token-1", request.Headers["Authorization"]);
                var message = JsonNode.Parse(request.Text)!["message"]!;
                Assert.AreEqual("Title", message["notification"]!["title"]!.GetValue<string>());
                Assert.AreEqual(notificationId.ToString(), message["data"]!["notificationId"]!.GetValue<string>());
                break;

            case NotificationPushServices.Apple:
                Assert.StartsWith("https://api.push.apple.com/3/device/aaaa", request.Address.AbsoluteUri);
                Assert.AreEqual("com.example.app", request.Headers["apns-topic"]);
                Assert.AreEqual("alert", request.Headers["apns-push-type"]);
                Assert.AreEqual("Title", JsonNode.Parse(request.Text)!["aps"]!["alert"]!["title"]!.GetValue<string>());
                CheckSignature(PushKeys.Apple, request.Headers["Authorization"]["bearer ".Length..]);
                break;

            case NotificationPushServices.Windows:
                Assert.AreEqual("wns/toast", request.Headers["X-WNS-Type"]);
                Assert.StartsWith("text/xml", request.Headers["Content-Type"]);
                Assert.Contains("<text>Title</text><text>Body</text>", request.Text);
                break;

            default:
                Assert.AreEqual("aes128gcm", request.Headers["Content-Encoding"]);
                Assert.AreEqual(notificationId.ToString("N"), request.Headers["Topic"]);
                var authorization = request.Headers["Authorization"];
                Assert.StartsWith("vapid t=", authorization);
                var parts = authorization["vapid t=".Length..].Split(", k=");
                var publicKey = Base64Url.DecodeFromChars(parts[1]);
                using (var key = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = publicKey[1..33], Y = publicKey[33..] } }))
                    CheckSignature(key, parts[0]);
                Assert.Contains("\"aud\":\"https://fcm.googleapis.com\"", Encoding.UTF8.GetString(Base64Url.DecodeFromChars(parts[0].Split('.')[1])).Replace("\\/", "/", StringComparison.Ordinal));
                break;
        }
    }

    private static void CheckSignature(ECDsa key, string token)
    {
        var end = token.LastIndexOf('.');
        Assert.IsTrue(key.VerifyData(Encoding.ASCII.GetBytes(token[..end]), Base64Url.DecodeFromChars(token.AsSpan(end + 1)), HashAlgorithmName.SHA256));
    }

    private static NotificationDeviceRegistration CreateDevice(NotificationPushServices service, string unique) => new()
    {
        DeviceId = Guid.NewGuid(),
        Address = PushKeys.CreateAddress(service, unique),
        Platform = PushKeys.GetPlatform(service),
        Version = "1.0",
        Language = "en"
    };

    private async Task<HttpStatusCode> RegisterAsync(
        NotificationServer server,
        NotificationPushServices service,
        string unique = "1",
        Guid? userId = null,
        string application = "app",
        Func<NotificationDeviceRegistration, NotificationDeviceRegistration>? change = null)
    {
        var device = CreateDevice(service, unique);
        using var client = server.CreateClient(userId);
        using var response = await client.PostAsJsonAsync(
            $"{NotificationRoutes.Devices}?application={application}",
            change?.Invoke(device) ?? device,
            NotificationJsonContext.Default.NotificationDeviceRegistration,
            TestContext.CancellationToken);

        return response.StatusCode;
    }

    private async Task<NotificationPushSettings> GetSettingsAsync(NotificationServer server, string application)
    {
        using var client = server.CreateClient();
        return (await client.GetFromJsonAsync($"{NotificationRoutes.Push}?application={application}", NotificationJsonContext.Default.NotificationPushSettings, TestContext.CancellationToken))!;
    }

    private async Task<List<NotificationDevice>> GetDevicesAsync(NotificationServer server)
    {
        List<NotificationDevice> devices = [];
        await server.UseDatabaseAsync(async context => devices = await context.Set<NotificationDevice>().AsNoTracking().ToListAsync(TestContext.CancellationToken));
        return devices;
    }

    private async Task<int> CountDevicesAsync(NotificationServer server) => (await GetDevicesAsync(server)).Count;

    private async Task UntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow + Patience;

        while (!await condition())
        {
            Assert.IsLessThan(deadline, DateTime.UtcNow, "It did not happen in time.");
            await Task.Delay(50, TestContext.CancellationToken);
        }
    }
}
