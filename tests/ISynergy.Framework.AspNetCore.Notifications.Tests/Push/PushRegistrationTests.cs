using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Extensions;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.AspNetCore.Notifications.Push;
using ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Push;

[TestClass]
public class PushRegistrationTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Configuration_FillsEverySetting()
    {
        var options = Read(new Dictionary<string, string?>
        {
            ["Google:ServiceAccount"] = "account",
            ["Apple:TeamId"] = "team",
            ["Apple:KeyId"] = "key",
            ["Apple:PrivateKey"] = "pem",
            ["Apple:UseSandbox"] = "true",
            ["Apple:BundleIds:app"] = "com.example.app",
            ["Windows:Applications:app:PackageSid"] = "S-1",
            ["Windows:Applications:app:ClientSecret"] = "secret",
            ["Web:Contact"] = "https://example.com",
            ["Web:AllowedHosts:0"] = "push.example.com"
        });

        Assert.AreEqual("account", options.Google.ServiceAccount);
        Assert.AreEqual(("team", "key", "pem", true), (options.Apple.TeamId, options.Apple.KeyId, options.Apple.PrivateKey, options.Apple.UseSandbox));
        Assert.AreEqual("com.example.app", options.Apple.BundleIds["app"]);
        Assert.AreEqual(("S-1", "secret"), (options.Windows.Applications["app"].PackageSid, options.Windows.Applications["app"].ClientSecret));
        Assert.AreEqual("https://example.com", options.Web.Contact);
        Assert.AreSequenceEqual(["push.example.com"], options.Web.AllowedHosts.ToArray());
    }

    [TestMethod]
    public void EmptyConfiguration_KeepsTheDefaults()
    {
        var options = Read([]);

        Assert.IsNull(options.Google.ServiceAccount);
        Assert.IsFalse(options.Apple.UseSandbox);
        Assert.IsEmpty(options.Windows.Applications);
        Assert.AreSequenceEqual(new NotificationPushOptions().Web.AllowedHosts.ToArray(), options.Web.AllowedHosts.ToArray());
    }

    [TestMethod]
    public async Task KeyForBrowsers_IsKeptAndReplacedOnlyWhenItCannotBeRead()
    {
        await using var server = await NotificationServer.StartAsync(configurePush: PushKeys.Configure);
        var scopes = server.Services.GetRequiredService<IServiceScopeFactory>();
        var protection = new EphemeralDataProtectionProvider();

        var first = await ReadKeyAsync(scopes, protection);
        var afterRestart = await ReadKeyAsync(scopes, protection);
        var afterLoss = await ReadKeyAsync(scopes, new EphemeralDataProtectionProvider());

        Assert.AreEqual(first, afterRestart);
        Assert.AreNotEqual(first, afterLoss);
        await server.UseDatabaseAsync(async context => Assert.AreEqual(1, await context.Set<NotificationKey>().CountAsync(TestContext.CancellationToken)));
    }

    private static NotificationPushOptions Read(Dictionary<string, string?> settings)
    {
        var builder = new Builder();
        builder.AddPush(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());

        using var services = builder.Services.BuildServiceProvider();
        return services.GetRequiredService<NotificationPushOptions>();
    }

    private async Task<string> ReadKeyAsync(IServiceScopeFactory scopes, IDataProtectionProvider protection)
    {
        using var store = new WebPushKeyStore<TestDbContext>(scopes, protection, TimeProvider.System, NullLogger<WebPushKeyStore<TestDbContext>>.Instance);
        return (await store.GetAsync(TestContext.CancellationToken)).PublicKey;
    }

    private sealed class Builder : INotificationServerBuilder
    {
        public IServiceCollection Services { get; } = new ServiceCollection();
    }
}
