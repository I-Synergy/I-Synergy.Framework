using Bunit;
using ISynergy.Framework.Notifications.Blazor.Extensions;
using ISynergy.Framework.Notifications.Client.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace ISynergy.Framework.Notifications.Blazor.Tests.Components;

[TestClass]
public class BrowserNotificationStoreTests
{
    private readonly BunitContext _context = new();

    public BrowserNotificationStoreTests() => _context.Services.AddWebNotifications(options => options.Application = "app");

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = null!;

    private INotificationStore Store => _context.Services.GetRequiredService<INotificationStore>();

    [TestCleanup]
    public async Task CleanupAsync() => await _context.DisposeAsync();

    [TestMethod]
    public async Task LocalStorage_KeepsTheValuesPerApplication()
    {
        _context.JSInterop.SetupVoid("localStorage.setItem", "isynergy.notifications.app.answers", "value").SetVoidResult();
        _context.JSInterop.Setup<string?>("localStorage.getItem", "isynergy.notifications.app.answers").SetResult("value");

        await Store.WriteAsync("answers", "value", TestContext.CancellationToken);

        Assert.AreEqual("value", await Store.ReadAsync("answers", TestContext.CancellationToken));
        _context.JSInterop.VerifyInvoke("localStorage.setItem");
    }

    [TestMethod]
    public async Task BlockedStorage_RemembersUntilThePageCloses()
    {
        _context.JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new JSException("Access is denied."));

        await Store.WriteAsync("answers", "first", TestContext.CancellationToken);
        Assert.AreEqual("first", await Store.ReadAsync("answers", TestContext.CancellationToken));
        await Store.WriteAsync("answers", "second", TestContext.CancellationToken);

        Assert.AreEqual("second", await Store.ReadAsync("answers", TestContext.CancellationToken));
        Assert.IsNull(await Store.ReadAsync("device", TestContext.CancellationToken));
        _context.JSInterop.VerifyInvoke("localStorage.setItem", 1);
    }

    [TestMethod]
    public async Task StorageThatCannotBeRead_IsEmpty()
    {
        _context.JSInterop.Setup<string?>("localStorage.getItem", _ => true).SetException(new JSException("Access is denied."));

        Assert.IsNull(await Store.ReadAsync("answers", TestContext.CancellationToken));
    }
}
