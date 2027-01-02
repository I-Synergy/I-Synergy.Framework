using Bunit;
using ISynergy.Framework.Notifications.Blazor.Components;
using ISynergy.Framework.Notifications.Blazor.Extensions;
using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.Notifications.Blazor.Tests.Components;

[TestClass]
public class NotificationOptInTests
{
    private static readonly NotificationPushSettings Settings = new([NotificationPushServices.Web], "server-key");

    private readonly BunitContext _context = new();
    private readonly BunitJSModuleInterop _script;

    public NotificationOptInTests()
    {
        _script = _context.JSInterop.SetupModule("./_content/I-Synergy.Framework.Notifications.Blazor/notifications.js");
        _script.Setup<string[]>("subscribe", "server-key").SetResult(["https://push.example.com/1", "public", "secret"]);
        _context.Services.AddWebNotifications(options => options.Application = "app");
    }

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = null!;

    [TestCleanup]
    public async Task CleanupAsync() => await _context.DisposeAsync();

    [TestMethod]
    public async Task NotAskedYet_OffersItAndRegistersAfterTheAnswer()
    {
        _script.Setup<string>("getPermission").SetResult("default");
        _script.Setup<string>("askPermission").SetResult("granted");
        var component = _context.Render<NotificationOptIn>();
        Assert.IsEmpty(component.FindAll("button"));

        Assert.IsNull(await GetAddressAsync());
        component.WaitForState(() => component.FindAll("button").Count == 1);
        await component.Find("button").ClickAsync();

        Assert.IsEmpty(component.FindAll("button"));
        _script.VerifyInvoke("askPermission");
    }

    [TestMethod]
    public async Task Granted_ReturnsTheSubscription()
    {
        _script.Setup<string>("getPermission").SetResult("granted");

        Assert.AreEqual(new NotificationAddress(NotificationPushServices.Web, "https://push.example.com/1", "public", "secret"), await GetAddressAsync());
    }

    [TestMethod]
    [DataRow("denied")]
    [DataRow("unsupported")]
    public async Task NotPossible_OffersNothing(string permission)
    {
        _script.Setup<string>("getPermission").SetResult(permission);
        var component = _context.Render<NotificationOptIn>();

        Assert.IsNull(await GetAddressAsync());
        Assert.IsEmpty(component.FindAll("button"));
        _script.VerifyNotInvoke("subscribe");
    }

    private Task<NotificationAddress?> GetAddressAsync() =>
        _context.Services.GetRequiredService<ISystemNotifications>().GetAddressAsync(Settings, TestContext.CancellationToken);
}
