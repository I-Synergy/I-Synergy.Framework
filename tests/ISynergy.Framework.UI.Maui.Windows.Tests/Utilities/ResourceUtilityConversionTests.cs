using ISynergy.Framework.UI.Utilities;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Globalization;

namespace ISynergy.Framework.UI.Maui.Utilities;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class ResourceUtilityConversionTests
{
    private enum Mode { Off, Fast }

    private static T? Find<T>(string text)
    {
        var resources = new ResourceDictionary { { "Value", text } };
        return resources.FindResource<T>("Value");
    }

    [TestMethod]
    public void Primitives_AreConverted()
    {
        Assert.AreEqual(42, Find<int>(" 42 "));
        Assert.IsTrue(Find<bool>("true"));
        Assert.AreEqual(1.5, Find<double>(1.5.ToString(CultureInfo.CurrentCulture)));
        Assert.AreEqual((int?)7, Find<int?>("7"));
        Assert.AreEqual("text", Find<string>("text"));
    }

    [TestMethod]
    public void EnumsGuidsTimeSpansAndUris_AreConverted()
    {
        Assert.AreEqual(Mode.Fast, Find<Mode>("fast"));
        Assert.AreEqual(Guid.Parse("11111111-1111-1111-1111-111111111111"), Find<Guid>("11111111-1111-1111-1111-111111111111"));
        Assert.AreEqual(TimeSpan.FromSeconds(90), Find<TimeSpan>("00:01:30"));
        Assert.AreEqual(new Uri("https://example.com/"), Find<Uri>("https://example.com/"));
    }

    [TestMethod]
    public void MauiValueTypes_AreConverted()
    {
        Assert.AreEqual(Color.FromArgb("#FF0000"), Find<Color>("#FF0000"));
        Assert.AreEqual(Colors.Red, Find<Color>("Red"));
        Assert.AreEqual(new Thickness(1, 2, 3, 4), Find<Thickness>("1,2,3,4"));
        Assert.AreEqual(new CornerRadius(5), Find<CornerRadius>("5"));
    }

    [TestMethod]
    public void InvalidOrUnsupportedValues_ReturnDefault()
    {
        Assert.AreEqual(0, Find<int>("not a number"));
        Assert.AreEqual(Mode.Off, Find<Mode>("nope"));
        Assert.IsNull(Find<Color>("not-a-color"));
        Assert.IsNull(Find<System.Text.StringBuilder>("x"));
    }
}
