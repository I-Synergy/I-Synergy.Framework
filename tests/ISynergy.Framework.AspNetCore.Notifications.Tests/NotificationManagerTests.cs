using ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;
using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.AspNetCore.Notifications.Enumerations;
using ISynergy.Framework.AspNetCore.Notifications.Extensions;
using ISynergy.Framework.AspNetCore.Notifications.Models;
using ISynergy.Framework.Notifications.Enumerations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests;

[TestClass]
public class NotificationManagerTests
{
    public TestContext TestContext { get; set; } = null!;

    public static IEnumerable<(Action<NotificationDraft> Change, NotificationErrors Expected)> Mistakes =>
    [
        (draft => draft.Texts.Clear(), NotificationErrors.EnglishRequired),
        (draft => draft.Texts["nl"] = new NotificationDraftText { Title = "Titel" }, NotificationErrors.TextIncomplete),
        (draft => draft.Texts["en"].Title = new string('a', 101), NotificationErrors.TextTooLong),
        (draft => draft.Texts["ja"] = new NotificationDraftText { Title = "a", Body = "b" }, NotificationErrors.LanguageUnknown),
        (draft => draft.Application = "unknown", NotificationErrors.ApplicationUnknown),
        (draft => draft.Audience = NotificationAudiences.User, NotificationErrors.UserUnknown),
        (draft => draft.Platforms = NotificationPlatforms.None, NotificationErrors.PlatformRequired),
        (draft => draft.OlderThanVersion = "new", NotificationErrors.VersionInvalid),
        (draft => (draft.Audience, draft.Application, draft.OlderThanVersion) = (NotificationAudiences.Everyone, null, "1.0"), NotificationErrors.VersionNeedsApplication),
        (draft => draft.EndsAt = DateTimeOffset.UtcNow.AddMinutes(-1), NotificationErrors.PeriodInvalid),
        (draft => (draft.Action, draft.ActionUrl) = (NotificationActions.Link, "https://example.org"), NotificationErrors.LinkNotAllowed),
        (draft => (draft.Action, draft.ActionUrl) = (NotificationActions.Link, "http://example.com"), NotificationErrors.LinkNotAllowed),
        (draft => (draft.Action, draft.ActionUrl) = (NotificationActions.Link, "https://example.com@example.org"), NotificationErrors.LinkNotAllowed),
        (draft => (draft.Action, draft.ActionUrl) = (NotificationActions.Link, "https://notexample.com"), NotificationErrors.LinkNotAllowed)
    ];

    [TestMethod]
    [DynamicData(nameof(Mistakes))]
    public async Task Send_WithAMistake_IsRefused(Action<NotificationDraft> change, NotificationErrors expected)
    {
        await using var server = await NotificationServer.StartAsync();
        var draft = NotificationServer.CreateDraft(NotificationAudiences.Application, "app");
        change(draft);

        var result = await server.Manager.SendAsync(draft, NotificationServer.Administrator, TestContext.CancellationToken);

        Assert.AreSequenceEqual(new[] { expected }, result.Errors.ToArray());
        Assert.IsNull(result.NotificationId);
        Assert.IsEmpty(server.Audit.Changes);
    }

    [TestMethod]
    public async Task Send_LinkOnASubdomain_IsAllowed()
    {
        await using var server = await NotificationServer.StartAsync();
        var draft = NotificationServer.CreateDraft(NotificationAudiences.Everyone);
        (draft.Action, draft.ActionUrl) = (NotificationActions.Link, "https://www.example.com/news");

        Assert.IsEmpty(await server.Manager.ValidateAsync(draft, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task SendAndWithdraw_AreRecorded()
    {
        await using var server = await NotificationServer.StartAsync();
        var userId = await server.AddUserAsync("user@example.com");

        var notificationId = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.User, "app", userId));
        Assert.IsTrue(await server.Manager.WithdrawAsync(notificationId, NotificationServer.Administrator, TestContext.CancellationToken));
        Assert.IsFalse(await server.Manager.WithdrawAsync(notificationId, NotificationServer.Administrator, TestContext.CancellationToken));

        Assert.AreSequenceEqual(
            new[]
            {
                new NotificationChange(notificationId, false, NotificationAudiences.User, "app", userId, NotificationServer.Administrator),
                new NotificationChange(notificationId, true, NotificationAudiences.User, "app", userId, NotificationServer.Administrator)
            },
            server.Audit.Changes.ToArray());
    }

    [TestMethod]
    public async Task Send_RefusedByTheAuditor_SavesNothing()
    {
        await using var server = await NotificationServer.StartAsync();
        server.Audit.Refuses = true;

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => server.Manager.SendAsync(
            NotificationServer.CreateDraft(NotificationAudiences.Everyone), NotificationServer.Administrator, TestContext.CancellationToken));

        Assert.IsEmpty(await server.Manager.GetNotificationsAsync(cancellationToken: TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task Overview_ShowsTheStatus()
    {
        await using var server = await NotificationServer.StartAsync();
        var planned = NotificationServer.CreateDraft(NotificationAudiences.Everyone);
        planned.StartsAt = DateTimeOffset.UtcNow.AddHours(1);
        await server.SendAsync(planned);
        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));

        var overview = await server.Manager.GetNotificationsAsync(cancellationToken: TestContext.CancellationToken);

        Assert.AreSequenceEqual(new[] { NotificationStatus.Active, NotificationStatus.Scheduled }, overview.Select(row => row.Status).ToArray());
    }

    [TestMethod]
    public async Task Start_RemovesWhatEndedLongAgo()
    {
        await using var server = await NotificationServer.StartAsync(options => options.RetentionPeriod = TimeSpan.FromDays(10));
        await server.UseDatabaseAsync(async context =>
        {
            context.AddRange(CreateEnded(5), CreateEnded(11));
            await context.SaveChangesAsync(TestContext.CancellationToken);
        });

        // Another instance on the same database does its cleaning when it starts.
        var scheduler = server.Services.GetServices<IHostedService>().Single(service => service.GetType().Name.StartsWith("NotificationScheduler", StringComparison.Ordinal));
        await scheduler.StopAsync(TestContext.CancellationToken);
        await scheduler.StartAsync(TestContext.CancellationToken);

        var remaining = 0;
        for (var attempt = 0; attempt < 100 && remaining != 1; attempt++)
        {
            await Task.Delay(50, TestContext.CancellationToken);
            await server.UseDatabaseAsync(async context => remaining = await context.Set<Notification>().CountAsync(TestContext.CancellationToken));
        }

        Assert.AreEqual(1, remaining);
    }

    [TestMethod]
    public void AddNotificationServer_WithoutPolicyOrAudiences_Explains()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        Assert.Contains("AdministratorPolicy", Assert.ThrowsExactly<InvalidOperationException>(() =>
            builder.AddNotificationServer<TestDbContext>(options => options.UseAudiences<TestAudiences>())).Message);
        Assert.Contains("UseAudiences", Assert.ThrowsExactly<InvalidOperationException>(() =>
            builder.AddNotificationServer<TestDbContext>(options => options.AdministratorPolicy = "Administrator")).Message);
    }

    private static Notification CreateEnded(int days) => new()
    {
        NotificationId = Guid.NewGuid(),
        Platforms = NotificationPlatforms.All,
        CreatedAt = DateTimeOffset.UtcNow.AddDays(-days - 1),
        StartsAt = DateTimeOffset.UtcNow.AddDays(-days - 1),
        EndsAt = DateTimeOffset.UtcNow.AddDays(-days)
    };
}
