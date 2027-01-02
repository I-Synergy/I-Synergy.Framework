using ISynergy.Framework.AspNetCore.Notifications.Enumerations;
using ISynergy.Framework.AspNetCore.Notifications.Services;
using System.Collections;
using System.Globalization;
using System.Resources;

namespace ISynergy.Framework.AspNetCore.Notifications.Tests.Components;

[TestClass]
public class ConsoleTextsTests
{
    private static readonly ResourceManager Resources = new("ISynergy.Framework.AspNetCore.Notifications.Properties.ConsoleTexts", typeof(ConsoleTexts).Assembly);

    private static string[] GetKeys(string language) =>
        [.. Resources.GetResourceSet(CultureInfo.GetCultureInfo(language), true, false)!.Cast<DictionaryEntry>().Select(entry => (string)entry.Key).Order()];

    [TestMethod]
    [DataRow("nl")]
    [DataRow("de")]
    [DataRow("fr")]
    [DataRow("es")]
    [DataRow("ar")]
    public void EveryLanguage_HasEveryText(string language) => Assert.AreSequenceEqual(GetKeys(string.Empty), GetKeys(language));

    [TestMethod]
    public void EveryErrorAndStatus_HasAText()
    {
        foreach (var key in Enum.GetNames<NotificationErrors>().Select(name => $"Error_{name}").Concat(Enum.GetNames<NotificationStatus>().Select(name => $"Status_{name}")))
            Assert.AreNotEqual(key, ConsoleTexts.Get(key));
    }
}
