using ISynergy.Framework.Notifications.Client.Enumerations;
using ISynergy.Framework.Notifications.Client.Models;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Maui.Pages;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using System.Globalization;

namespace ISynergy.Framework.Notifications.Maui.Tests.Pages;

[TestClass]
public class NotificationPageTests
{
    [TestMethod]
    public async Task Ok_Confirms()
    {
        var page = CreatePage(CreatePrompt());

        Click(page, "NotificationConfirm");

        Assert.AreEqual(NotificationResults.Confirmed, await page.Answer);
    }

    [TestMethod]
    [DataRow("NotificationInAnHour", NotificationResults.SnoozedForAnHour)]
    [DataRow("NotificationInADay", NotificationResults.SnoozedForADay)]
    public async Task Later_AsksWhen(string button, NotificationResults expected)
    {
        var page = CreatePage(CreatePrompt());

        Click(page, "NotificationLater");
        Assert.IsFalse(page.Answer.IsCompleted);
        Click(page, button);

        Assert.AreEqual(expected, await page.Answer);
    }

    [TestMethod]
    public void BackButton_AsksWhenInsteadOfClosing()
    {
        var page = CreatePage(CreatePrompt());

        Assert.IsTrue(page.SendBackButtonPressed());

        Assert.IsFalse(page.Answer.IsCompleted);
        Assert.IsNotNull(Find(page, "NotificationInAnHour"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Action_OnlyAnswersWhenThePageOpened(bool opens)
    {
        Uri? opened = null;
        var address = new Uri("https://example.com/news");
        var page = CreatePage(CreatePrompt() with { Action = NotificationActions.Link, ActionUrl = address }, uri =>
        {
            opened = uri;
            return Task.FromResult(opens);
        });

        Click(page, "NotificationAction");

        Assert.AreEqual(address, opened);
        Assert.AreEqual(opens, page.Answer.IsCompleted);
    }

    [TestMethod]
    public void WithoutAction_HasNoExtraButton() => Assert.IsNull(Find(CreatePage(CreatePrompt()), "NotificationAction"));

    [TestMethod]
    public void ArabicMessage_ReadsFromTheRight()
    {
        var page = CreatePage(CreatePrompt() with { Language = "ar", IsRightToLeft = true });

        Assert.AreEqual(FlowDirection.RightToLeft, ((Label)Find(page, "NotificationBody")!).FlowDirection);
    }

    private static NotificationPage CreatePage(NotificationPrompt prompt, Func<Uri, Task<bool>>? open = null) =>
        new(prompt, open ?? (_ => Task.FromResult(true)));

    private static void Click(NotificationPage page, string button) => ((Button)Find(page, button)!).SendClicked();

    private static Element? Find(NotificationPage page, string automationId) =>
        ((IVisualTreeElement)page).GetVisualTreeDescendants().OfType<Element>().FirstOrDefault(element => element.AutomationId == automationId);

    private static NotificationPrompt CreatePrompt() => new()
    {
        Id = Guid.NewGuid(),
        Title = "Title",
        Body = "Body",
        Language = "en",
        Labels = NotificationLabels.For(CultureInfo.InvariantCulture)
    };
}
