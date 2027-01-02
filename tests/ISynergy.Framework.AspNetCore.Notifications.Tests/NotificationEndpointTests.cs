using ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;
using ISynergy.Framework.AspNetCore.Notifications.Entities;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using ISynergy.Framework.Notifications.Serialization;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests;

[TestClass]
public class NotificationEndpointTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task Public_HoldsWhatIsForEveryoneAndForThatApplication()
    {
        await using var server = await NotificationServer.StartAsync();
        var userId = await server.AddUserAsync("user@example.com");
        var everyone = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));
        var application = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Application, "app"));
        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Application, "other"));
        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.User, userId: userId));

        var list = await GetPublicAsync(server);

        Assert.AreSequenceEqual(new[] { everyone, application }, list.Messages.Select(message => message.Id).ToArray(), SequenceOrder.InAnyOrder);
    }

    [TestMethod]
    public async Task Public_LeavesOutWhatIsPlannedOrWithdrawn()
    {
        await using var server = await NotificationServer.StartAsync();
        var planned = NotificationServer.CreateDraft(NotificationAudiences.Everyone);
        planned.StartsAt = DateTimeOffset.UtcNow.AddHours(1);
        await server.SendAsync(planned);
        var withdrawn = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));
        Assert.HasCount(1, (await GetPublicAsync(server)).Messages);

        Assert.IsTrue(await server.Manager.WithdrawAsync(withdrawn, NotificationServer.Administrator, TestContext.CancellationToken));

        Assert.IsEmpty((await GetPublicAsync(server)).Messages);
    }

    [TestMethod]
    public async Task Personal_HoldsOnlyWhatIsForThatUser()
    {
        await using var server = await NotificationServer.StartAsync();
        var userId = await server.AddUserAsync("user@example.com");
        var other = await server.AddUserAsync("other@example.com");
        var mine = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.User, userId: userId));
        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.User, "other", userId));
        await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.User, userId: other));

        var list = await GetPersonalAsync(server, userId);

        Assert.AreSequenceEqual(new[] { mine }, list.Messages.Select(message => message.Id).ToArray());
    }

    [TestMethod]
    public async Task Personal_WithoutToken_IsRefused()
    {
        await using var server = await NotificationServer.StartAsync();
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/notifications/personal?application=app", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task Confirm_ByName_CountsOnceAndReachesTheOtherDevices()
    {
        await using var server = await NotificationServer.StartAsync();
        var userId = await server.AddUserAsync("user@example.com");
        var notificationId = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));

        Assert.AreEqual(HttpStatusCode.NoContent, await ConfirmAsync(server, notificationId, userId));
        Assert.AreEqual(HttpStatusCode.NoContent, await ConfirmAsync(server, notificationId, userId));

        var overview = (await server.Manager.GetNotificationsAsync(cancellationToken: TestContext.CancellationToken)).Single();
        Assert.AreEqual(1, overview.ConfirmedByName);
        Assert.AreEqual(0, overview.ConfirmedAnonymously);
        Assert.AreEqual("user@example.com", (await server.Manager.GetConfirmationsAsync(notificationId, cancellationToken: TestContext.CancellationToken)).Single().Name);
        Assert.Contains(notificationId, (await GetPersonalAsync(server, userId)).Confirmed);
    }

    [TestMethod]
    public async Task Confirm_WithoutAccount_IsCounted()
    {
        await using var server = await NotificationServer.StartAsync();
        var notificationId = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Application, "app"));

        Assert.AreEqual(HttpStatusCode.NoContent, await ConfirmAsync(server, notificationId));

        Assert.AreEqual(1, (await server.Manager.GetNotificationsAsync(cancellationToken: TestContext.CancellationToken)).Single().ConfirmedAnonymously);
    }

    [TestMethod]
    public async Task Confirm_SomebodyElsesMessage_IsNotFound()
    {
        await using var server = await NotificationServer.StartAsync();
        var userId = await server.AddUserAsync("user@example.com");
        var other = await server.AddUserAsync("other@example.com");
        var notificationId = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.User, userId: userId));

        Assert.AreEqual(HttpStatusCode.NotFound, await ConfirmAsync(server, notificationId, other));
        Assert.AreEqual(HttpStatusCode.NotFound, await ConfirmAsync(server, notificationId));
        Assert.AreEqual(HttpStatusCode.NoContent, await ConfirmAsync(server, notificationId, userId));
        Assert.IsEmpty((await GetPersonalAsync(server, userId)).Messages);
    }

    [TestMethod]
    public async Task Confirm_WithARefusedToken_IsNotCountedAsAnonymous()
    {
        await using var server = await NotificationServer.StartAsync();
        var notificationId = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));

        Assert.AreEqual(HttpStatusCode.Unauthorized, await ConfirmAsync(server, notificationId, token: "expired"));

        Assert.AreEqual(0, (await server.Manager.GetNotificationsAsync(cancellationToken: TestContext.CancellationToken)).Single().ConfirmedAnonymously);
    }

    [TestMethod]
    public async Task Confirm_AccountThatNoLongerExists_ChangesNothing()
    {
        await using var server = await NotificationServer.StartAsync();
        var notificationId = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));

        Assert.AreEqual(HttpStatusCode.NotFound, await ConfirmAsync(server, notificationId, Guid.NewGuid()));
    }

    [TestMethod]
    public async Task DeletedUser_TakesTheConfirmationsAlong()
    {
        await using var server = await NotificationServer.StartAsync();
        var userId = await server.AddUserAsync("user@example.com");
        var notificationId = await server.SendAsync(NotificationServer.CreateDraft(NotificationAudiences.Everyone));
        await ConfirmAsync(server, notificationId, userId);

        await server.UseDatabaseAsync(async context =>
        {
            await context.Users.Where(user => user.Id == userId).ExecuteDeleteAsync(TestContext.CancellationToken);
            Assert.AreEqual(0, await context.Set<NotificationRecipient>().CountAsync(TestContext.CancellationToken));
        });
    }

    [TestMethod]
    public async Task TooManyRequests_AreRefused()
    {
        await using var server = await NotificationServer.StartAsync(options => options.RequestsPerMinute = 2);
        using var client = server.CreateClient();

        List<HttpStatusCode> answers = [];
        for (var index = 0; index < 3; index++)
        {
            using var response = await client.GetAsync("/notifications/public", TestContext.CancellationToken);
            answers.Add(response.StatusCode);
        }

        Assert.AreEqual(HttpStatusCode.OK, answers[1]);
        Assert.AreNotEqual(HttpStatusCode.OK, answers[2]);
    }

    private async Task<NotificationList> GetPublicAsync(NotificationServer server)
    {
        using var client = server.CreateClient();
        return (await client.GetFromJsonAsync("/notifications/public?application=app", NotificationJsonContext.Default.NotificationList, TestContext.CancellationToken))!;
    }

    private async Task<PersonalNotificationList> GetPersonalAsync(NotificationServer server, Guid userId)
    {
        using var client = server.CreateClient(userId);
        return (await client.GetFromJsonAsync("/notifications/personal?application=app", NotificationJsonContext.Default.PersonalNotificationList, TestContext.CancellationToken))!;
    }

    private async Task<HttpStatusCode> ConfirmAsync(NotificationServer server, Guid notificationId, Guid? userId = null, string? token = null)
    {
        using var client = server.CreateClient(userId, token);
        using var response = await client.PostAsync($"/notifications/{notificationId}/confirm?application=app", null, TestContext.CancellationToken);
        return response.StatusCode;
    }
}
