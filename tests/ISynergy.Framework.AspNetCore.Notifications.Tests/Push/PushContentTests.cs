using ISynergy.Framework.AspNetCore.Notifications.Push;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Push;

[TestClass]
public class PushContentTests
{
    [TestMethod]
    public void Shorten_LeavesAShortTextAlone() => Assert.AreEqual("Short", PushContent.Shorten("Short"));

    [TestMethod]
    public void Shorten_NeverCutsACharacterInTwo()
    {
        var shortened = PushContent.Shorten(new string('a', PushContent.LongestBody - 2) + "\U0001F600 and more");

        Assert.AreEqual(new string('a', PushContent.LongestBody - 2) + "\u2026", shortened);
    }
}
