using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;

/// <summary>Keys that are made for the tests.</summary>
internal static class PushKeys
{
    public static readonly RSA Google = RSA.Create(2048);

    public static readonly ECDsa Apple = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public static void Configure(NotificationPushOptions options)
    {
        options.Google.ServiceAccount = new JsonObject
        {
            ["project_id"] = "test-project",
            ["client_email"] = "sender@test-project.iam.gserviceaccount.com",
            ["private_key"] = Google.ExportPkcs8PrivateKeyPem()
        }.ToJsonString();

        options.Apple.TeamId = "TEAM123456";
        options.Apple.KeyId = "KEY1234567";
        options.Apple.PrivateKey = Apple.ExportPkcs8PrivateKeyPem();
        options.Apple.BundleIds["app"] = "com.example.app";

        options.Windows.Applications["app"] = new WindowsPushCredentials { PackageSid = "S-1-15-2-1", ClientSecret = "windows-secret" };
        options.Web.Contact = "https://example.com";
    }

    public static NotificationAddress CreateAddress(NotificationPushServices service, string unique = "1") => service switch
    {
        NotificationPushServices.Google => new NotificationAddress(service, $"google-token:{unique.PadLeft(20, '0')}"),
        NotificationPushServices.Apple => new NotificationAddress(service, unique.PadLeft(64, 'a')),
        NotificationPushServices.Windows => new NotificationAddress(service, $"https://db5.notify.windows.com/?token={unique}"),
        _ => new NotificationAddress(
            service,
            $"https://fcm.googleapis.com/fcm/send/{unique}",
            "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4",
            Base64Url.EncodeToString(new byte[16]))
    };

    public static NotificationPlatforms GetPlatform(NotificationPushServices service) => service switch
    {
        NotificationPushServices.Google => NotificationPlatforms.Android,
        NotificationPushServices.Apple => NotificationPlatforms.iOS,
        NotificationPushServices.Windows => NotificationPlatforms.Windows,
        _ => NotificationPlatforms.Web
    };
}
