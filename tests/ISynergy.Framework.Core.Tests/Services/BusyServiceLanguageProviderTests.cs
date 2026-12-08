using ISynergy.Framework.Core.Localization;
using ISynergy.Framework.Globalization.Abstractions.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Reflection;

namespace ISynergy.Framework.Core.Services;

[TestClass]
public class BusyServiceLanguageProviderTests
{
    [TestMethod]
    public void Default_LanguageServiceSuppliedAfterCreation_UsesSuppliedMessage()
    {
        var field = typeof(LanguageServiceProvider).GetField("_current", BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("LanguageServiceProvider backing field not found.");
        var previous = field.GetValue(null);

        try
        {
            var busyService = BusyService.Default;

            var language = new Mock<ILanguageService>();
            language.Setup(x => x.GetString("PleaseWait")).Returns("Localized wait");
            LanguageServiceProvider.Default = language.Object;

            busyService.StartBusy();

            Assert.AreEqual("Localized wait", busyService.BusyMessage);
            busyService.StopBusy();
        }
        finally
        {
            field.SetValue(null, previous);
        }
    }
}
