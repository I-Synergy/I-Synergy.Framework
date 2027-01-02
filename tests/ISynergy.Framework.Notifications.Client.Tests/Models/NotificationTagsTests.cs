namespace ISynergy.Framework.Notifications.Client.Tests.Models;

[TestClass]
public class NotificationTagsTests
{
    private static readonly Guid Notification = new("0f8fad5b-d9cb-469f-a165-70867728950e");

    [TestMethod]
    public void For_HasNoPunctuation() => Assert.AreEqual("0f8fad5bd9cb469fa16570867728950e", NotificationTags.For(Notification));

    [TestMethod]
    public void ForWindows_IsNotLongerThanWindowsAllows() => Assert.AreEqual("0f8fad5bd9cb469f", NotificationTags.ForWindows(Notification));
}
