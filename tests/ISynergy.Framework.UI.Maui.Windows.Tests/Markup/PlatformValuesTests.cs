using ISynergy.Framework.UI.Markup;
using Microsoft.Maui.Devices;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.UI.Maui.Markup;

// These replace the {OnPlatform} markup extension, which the trimmer removes; the values must stay what the XAML said.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class PlatformValuesTests
{
    [TestMethod]
    public void For_SelectsValueOnlyOnTheMatchingPlatform()
    {
        Assert.AreEqual(1, PlatformValues.For(DevicePlatform.WinUI, DevicePlatform.WinUI, 1, 2));
        Assert.AreEqual(2, PlatformValues.For(DevicePlatform.Android, DevicePlatform.WinUI, 1, 2));
        Assert.AreEqual(2, PlatformValues.For(DevicePlatform.iOS, DevicePlatform.MacCatalyst, 1, 2));
        Assert.AreEqual(1, PlatformValues.For(DevicePlatform.MacCatalyst, DevicePlatform.MacCatalyst, 1, 2));
    }

    [TestMethod]
    public void OnWindows_ValuesMatchTheReplacedOnPlatformMarkup()
    {
        Assert.AreEqual(32d, PlatformValues.ImageButtonSize);
        Assert.AreEqual(18d, PlatformValues.ImageButtonIconSize);
        Assert.AreEqual(600d, PlatformValues.DialogContentWidth);
        Assert.IsTrue(PlatformValues.IsWinUI);
        Assert.IsFalse(PlatformValues.IsMacCatalyst);
    }
}
