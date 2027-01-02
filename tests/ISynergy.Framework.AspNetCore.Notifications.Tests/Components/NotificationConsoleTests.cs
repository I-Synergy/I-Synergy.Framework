using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;
using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Components;
using ISynergy.Framework.AspNetCore.Notifications.Options;
using ISynergy.Framework.Notifications.Enumerations;
using Microsoft.Extensions.DependencyInjection;
using System.Globalization;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Components;

[TestClass]
public class NotificationConsoleTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private CultureInfo _culture = null!;

    [TestInitialize]
    public void Initialize()
    {
        _culture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
    }

    [TestCleanup]
    public void Cleanup() => CultureInfo.CurrentUICulture = _culture;

    [TestMethod]
    public async Task NotAnAdministrator_SeesNothing()
    {
        await using var server = await NotificationServer.StartAsync();
        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));
        await using var context = CreateContext(server, out _, isAdministrator: false);

        var console = context.Render<NotificationConsole>();

        Assert.IsEmpty(console.FindAll("button"));
        Assert.DoesNotContain("Title", console.Markup);
    }

    [TestMethod]
    public async Task Administrator_WritesPreviewsSendsAndWithdraws()
    {
        await using var server = await NotificationServer.StartAsync();
        await server.AddUserAsync("user@example.com");
        await using var context = CreateContext(server, out _);
        var console = context.Render<NotificationConsole>();
        await console.WaitForStateAsync(() => console.Markup.Contains("No messages yet.", StringComparison.Ordinal), Patience);

        await FindButton(console, "New message").ClickAsync();
        await console.Find("input[type=radio][value=User]").ChangeAsync(new() { Value = nameof(NotificationAudiences.User) });
        await console.Find("input[type=email]").InputAsync(new() { Value = "user@example.com" });
        await FindButton(console, "Find").ClickAsync();
        await console.Find("input[type=text]").ChangeAsync(new() { Value = "Maintenance" });
        await console.Find("textarea").ChangeAsync(new() { Value = "We are back soon." });
        await console.Find("form").SubmitAsync();

        Assert.Contains("user@example.com", console.Markup);
        Assert.IsEmpty(await server.Manager.GetNotificationsAsync());

        await FindButton(console, "Send").ClickAsync();
        await console.WaitForStateAsync(() => console.Markup.Contains("The message was sent.", StringComparison.Ordinal), Patience);
        Assert.AreEqual(NotificationServer.Administrator, server.Audit.Changes.Single().Administrator);

        await FindButton(console, "Withdraw").ClickAsync();
        Assert.IsFalse(server.Audit.Changes[^1].IsWithdrawal);
        await console.Find("[role=alertdialog] button:last-child").ClickAsync();
        await console.WaitForStateAsync(() => console.Markup.Contains("The message was withdrawn.", StringComparison.Ordinal), Patience);
        Assert.IsTrue(server.Audit.Changes[^1].IsWithdrawal);
    }

    [TestMethod]
    public async Task Preview_WithoutEnglish_ShowsWhatIsMissing()
    {
        await using var server = await NotificationServer.StartAsync();
        await using var context = CreateContext(server, out _);
        var console = context.Render<NotificationConsole>();
        await console.WaitForStateAsync(() => console.FindAll("button").Count == 1, Patience);

        await FindButton(console, "New message").ClickAsync();
        await console.Find("form").SubmitAsync();

        Assert.Contains("Write the title and the text in English.", console.Find("[role=alert]").TextContent);
        Assert.Contains("Choose an application.", console.Find("[role=alert]").TextContent);
    }

    [TestMethod]
    public async Task LostRights_StopTheNextAction()
    {
        await using var server = await NotificationServer.StartAsync();
        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));
        await using var context = CreateContext(server, out var authorization);
        var console = context.Render<NotificationConsole>();
        await console.WaitForStateAsync(() => console.FindAll("tbody tr").Count == 1, Patience);
        await FindButton(console, "Withdraw").ClickAsync();

        authorization.SetPolicies();
        var confirm = console.FindAll("[role=alertdialog] button");
        if (confirm.Count > 0)
            await confirm[^1].ClickAsync();

        Assert.HasCount(1, server.Audit.Changes);
    }

    private static BunitContext CreateContext(NotificationServer server, out BunitAuthorizationContext authorization, bool isAdministrator = true)
    {
        var context = new BunitContext();
        context.JSInterop.SetupModule("./_content/I-Synergy.Framework.AspNetCore.Notifications/console.js")
            .Setup<string>("getTimeZone").SetResult("Europe/Amsterdam");
        context.Services.AddSingleton(server.Services.GetRequiredService<INotificationManager>());
        context.Services.AddSingleton(server.Services.GetRequiredService<NotificationServerOptions>());

        authorization = context.AddAuthorization();
        authorization.SetAuthorized(NotificationServer.Administrator.Name!);
        authorization.SetClaims(new System.Security.Claims.Claim("sub", NotificationServer.Administrator.UserId.ToString()!));

        if (isAdministrator)
            authorization.SetPolicies("Administrator");

        return context;
    }

    private static IElement FindButton(IRenderedComponent<NotificationConsole> console, string text) =>
        console.FindAll("button").Single(button => button.TextContent.Trim() == text);
}
