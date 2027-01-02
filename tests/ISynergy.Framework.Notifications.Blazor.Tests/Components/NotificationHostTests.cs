using Bunit;
using ISynergy.Framework.Notifications.Blazor.Components;
using ISynergy.Framework.Notifications.Blazor.Extensions;
using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Models;
using ISynergy.Framework.Notifications.Client.Options;
using ISynergy.Framework.Notifications.Enumerations;
using Microsoft.Extensions.DependencyInjection;
using System.Globalization;

namespace ISynergy.Framework.Notifications.Blazor.Tests.Components;

[TestClass]
public class NotificationHostTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = null!;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    [TestMethod]
    public async Task Ok_Confirms()
    {
        await using var context = CreateContext();
        var (host, answer) = Show(context, CreatePrompt());

        await host.Find(".notification__button--primary").ClickAsync();

        Assert.AreEqual(NotificationResults.Confirmed, await answer.WaitAsync(Patience, TestContext.CancellationToken));
        await host.WaitForStateAsync(() => host.FindAll("dialog").Count == 0);
    }

    [TestMethod]
    [DataRow(0, NotificationResults.SnoozedForAnHour)]
    [DataRow(1, NotificationResults.SnoozedForADay)]
    public async Task Later_AsksWhen(int button, NotificationResults expected)
    {
        await using var context = CreateContext();
        var (host, answer) = Show(context, CreatePrompt());

        await host.Find("button").ClickAsync();
        Assert.IsFalse(answer.IsCompleted);
        await host.FindAll("button")[button].ClickAsync();

        Assert.AreEqual(expected, await answer.WaitAsync(Patience, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task Link_OpensInANewTab()
    {
        await using var context = CreateContext();
        var (host, answer) = Show(context, CreatePrompt() with { Action = NotificationActions.Link, ActionUrl = new Uri("https://example.com/news") });

        var link = host.Find("a");
        Assert.AreEqual("https://example.com/news", link.GetAttribute("href"));
        Assert.AreEqual("noopener noreferrer", link.GetAttribute("rel"));
        await link.ClickAsync();

        Assert.AreEqual(NotificationResults.ActionOpened, await answer.WaitAsync(Patience, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task Update_LoadsThePageAgain()
    {
        await using var context = CreateContext();
        var (host, answer) = Show(context, CreatePrompt() with { Action = NotificationActions.Update });

        await host.FindAll("button")[^1].ClickAsync();

        Assert.AreEqual(NotificationResults.ActionOpened, await answer.WaitAsync(Patience, TestContext.CancellationToken));
        context.JSInterop.VerifyInvoke("reload");
    }

    [TestMethod]
    public async Task TextOfTheMessage_IsNeverMarkup()
    {
        await using var context = CreateContext();
        var (host, _) = Show(context, CreatePrompt() with { Body = "<img src=x onerror=alert(1)>" });

        Assert.IsEmpty(host.FindAll("img"));
        Assert.AreEqual("<img src=x onerror=alert(1)>", host.Find(".notification__body").TextContent);
    }

    [TestMethod]
    public async Task HostThatGoes_LeavesTheMessageUnanswered()
    {
        await using var context = CreateContext();
        var (_, answer) = Show(context, CreatePrompt());

        await context.DisposeComponentsAsync();

        Assert.AreEqual(NotificationResults.None, await answer.WaitAsync(Patience, TestContext.CancellationToken));
    }

    [TestMethod]
    public void AddWebNotifications_IsForTheWeb()
    {
        var services = new ServiceCollection().AddWebNotifications(options => options.Application = "app");

        var options = (NotificationClientOptions)services.Single(service => service.ServiceType == typeof(NotificationClientOptions)).ImplementationInstance!;
        Assert.AreEqual(NotificationPlatforms.Web, options.Platform);
    }

    private static BunitContext CreateContext()
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.JSInterop.SetupModule("./_content/I-Synergy.Framework.Notifications.Blazor/notifications.js").Mode = JSRuntimeMode.Loose;
        context.Services.AddWebNotifications(options => options.Application = "app");
        return context;
    }

    private static (IRenderedComponent<NotificationHost> Host, Task<NotificationResults> Answer) Show(BunitContext context, NotificationPrompt prompt)
    {
        var host = context.Render<NotificationHost>();
        var answer = context.Services.GetRequiredService<INotificationPresenter>().ShowAsync(prompt, CancellationToken.None);
        host.WaitForState(() => host.FindAll("dialog").Count == 1, Patience);
        return (host, answer);
    }

    private static NotificationPrompt CreatePrompt() => new()
    {
        Id = Guid.NewGuid(),
        Title = "Title",
        Body = "Body",
        Language = "en",
        Labels = NotificationLabels.For(CultureInfo.InvariantCulture)
    };
}
