using ISynergy.Framework.UI.Controls;
using Microsoft.Maui.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.UI.Maui.Controls;

// The border replaces {TemplateBinding} on the six size properties of the dialog templates.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class TemplatedParentSizedBorderTests
{
    private static (ContentView Parent, TemplatedParentSizedBorder Border) Apply(ContentView parent)
    {
        TemplatedParentSizedBorder? border = null;
        parent.ControlTemplate = new ControlTemplate(() => border = new TemplatedParentSizedBorder());
        Assert.IsNotNull(border, "The control template was not applied.");
        return (parent, border);
    }

    [TestMethod]
    public void SizesFollowTheTemplatedParent() => WinUiTestHost.Run(() =>
    {
        var (_, border) = Apply(new ContentView
        {
            WidthRequest = 600,
            HeightRequest = 400,
            MaximumWidthRequest = 700,
            MaximumHeightRequest = 500,
            MinimumWidthRequest = 100,
            MinimumHeightRequest = 50
        });

        Assert.AreEqual(600, border.WidthRequest);
        Assert.AreEqual(400, border.HeightRequest);
        Assert.AreEqual(700, border.MaximumWidthRequest);
        Assert.AreEqual(500, border.MaximumHeightRequest);
        Assert.AreEqual(100, border.MinimumWidthRequest);
        Assert.AreEqual(50, border.MinimumHeightRequest);
    });

    [TestMethod]
    public void LaterChangesOfTheTemplatedParentAreFollowed() => WinUiTestHost.Run(() =>
    {
        var (parent, border) = Apply(new ContentView { WidthRequest = 600 });

        parent.WidthRequest = 320;

        Assert.AreEqual(320, border.WidthRequest);
    });
}
