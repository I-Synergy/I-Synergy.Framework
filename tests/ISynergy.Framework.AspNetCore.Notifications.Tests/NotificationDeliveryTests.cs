using ISynergy.Framework.AspNetCore.Notifications.Tests.Fixtures;
using ISynergy.Framework.Notifications.Client.Abstractions;
using ISynergy.Framework.Notifications.Client.Extensions;
using ISynergy.Framework.Notifications.Client.Options;
using ISynergy.Framework.Notifications.Enumerations;
using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests;

/// <summary>The server and the client together, over a real network connection.</summary>
[TestClass]
public class NotificationDeliveryTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(NotificationAudiences.Everyone, false)]
    [DataRow(NotificationAudiences.Application, false)]
    [DataRow(NotificationAudiences.Everyone, true)]
    [DataRow(NotificationAudiences.User, true)]
    public async Task OpenApplication_ShowsANewMessageAndConfirmsIt(NotificationAudiences audience, bool signedIn)
    {
        await using var server = await NotificationServer.StartAsync();
        var userId = await server.AddUserAsync("user@example.com");
        await using var application = await StartApplicationAsync(server, signedIn ? userId : null);

        var notificationId = await server.SendAsync(NotificationServer.CreateDraft(
            audience,
            audience == NotificationAudiences.Application ? "app" : null,
            audience == NotificationAudiences.User ? userId : null));

        var prompt = await application.GetRequiredService<TestPresenter>().Shown.Reader.ReadAsync(TestContext.CancellationToken).AsTask().WaitAsync(Patience, TestContext.CancellationToken);
        Assert.AreEqual(notificationId, prompt.Id);

        await UntilAsync(async () =>
        {
            var overview = (await server.Manager.GetNotificationsAsync(cancellationToken: TestContext.CancellationToken)).Single();
            return (overview.ConfirmedByName, overview.ConfirmedAnonymously) == (signedIn ? (1, 0) : (0, 1));
        });
    }

    [TestMethod]
    public async Task PlannedMessage_ShowsWhenItStarts()
    {
        await using var server = await NotificationServer.StartAsync();
        await using var application = await StartApplicationAsync(server, null);
        var draft = NotificationServer.CreateDraft(NotificationAudiences.Application, "app");
        draft.StartsAt = DateTimeOffset.UtcNow.AddSeconds(2);

        await server.SendAsync(draft);

        var shown = application.GetRequiredService<TestPresenter>().Shown.Reader;
        Assert.IsFalse(shown.TryRead(out _));
        await shown.ReadAsync(TestContext.CancellationToken).AsTask().WaitAsync(Patience, TestContext.CancellationToken);
        Assert.IsGreaterThanOrEqualTo(draft.StartsAt.Value, DateTimeOffset.UtcNow);
    }

    private async Task<ServiceProvider> StartApplicationAsync(NotificationServer server, Guid? userId)
    {
        var options = new NotificationClientOptions
        {
            Server = server.Address,
            Application = "app",
            Version = "1.0",
            Platform = NotificationPlatforms.Android
        };
        options.UseAccessToken((_, _) => Task.FromResult(userId?.ToString()));

        var application = new ServiceCollection()
            .AddNotificationClient<TestPresenter, TestStore>(options)
            .BuildServiceProvider();
        application.GetRequiredService<INotificationService>().Start();

        // The next refresh would be in a quarter of an hour, so what arrives now came over the live connection.
        await Task.Delay(1500, TestContext.CancellationToken);
        return application;
    }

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
