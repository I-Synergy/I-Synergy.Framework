using ISynergy.Framework.Notifications.Client.Models;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Models;
using System.Globalization;

namespace ISynergy.Framework.Notifications.Client.Tests.Models;

[TestClass]
public class NotificationModelTests
{
    [TestMethod]
    [DataRow("1.9", "2.0", true)]
    [DataRow("2.0", "2.0.0", false)]
    [DataRow("2.10", "2.9", false)]
    [DataRow("2027.10102.10447", "2027.10103", true)]
    [DataRow("unknown", "2.0", false)]
    [DataRow(null, "2.0", false)]
    public void IsOlder_ComparesNumbers(string? version, string limit, bool expected) =>
        Assert.AreEqual(expected, NotificationVersion.IsOlder(version, limit));

    [TestMethod]
    [DataRow("")]
    [DataRow("1.2.3.4.5")]
    [DataRow("-1.0")]
    [DataRow("1.0-beta")]
    [DataRow("99999999999")]
    public void TryParse_NoVersion_IsRefused(string value) => Assert.IsFalse(NotificationVersion.TryParse(value, out _));

    [TestMethod]
    [DataRow("nl-NL", "nl")]
    [DataRow("fr", "en")]
    public void GetText_FallsBackToEnglish(string culture, string expected)
    {
        var message = new NotificationMessage
        {
            Id = Guid.NewGuid(),
            Texts = new Dictionary<string, NotificationText> { ["en"] = new("Title", "Body"), ["nl"] = new("Titel", "Tekst") }
        };

        Assert.IsNotNull(message.GetText(CultureInfo.GetCultureInfo(culture), out var language));
        Assert.AreEqual(expected, language);
    }

    [TestMethod]
    public void Labels_UnknownLanguage_IsEnglish()
    {
        Assert.AreEqual("Later", NotificationLabels.For(CultureInfo.GetCultureInfo("ja")).Later);
        Assert.AreEqual("Bijwerken", NotificationLabels.For(CultureInfo.GetCultureInfo("nl-BE")).ForAction(NotificationActions.Update));
    }

    [TestMethod]
    [DataRow("/notifications/public", true)]
    [DataRow("/monitor/negotiate", true)]
    [DataRow("/notifications/9d2f7d9e-7d0e-4d67-8f3c-0a6a6a3d3f11/confirm", true)]
    [DataRow("/notifications/all/confirm", false)]
    [DataRow("/notifications/confirm", false)]
    [DataRow("/monitor/other", false)]
    [DataRow("/connect/token", false)]
    [DataRow(null, false)]
    public void Contains_OnlyTheRoutesOfNotifications(string? path, bool expected) =>
        Assert.AreEqual(expected, NotificationRoutes.Contains(path));
}
