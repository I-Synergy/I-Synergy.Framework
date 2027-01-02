using ISynergy.Framework.UI.Extensions;
using Microsoft.UI.Xaml;

namespace ISynergy.Framework.UI.WinUI.Extensions;

/// <summary>
/// Tests for the parts of <see cref="FrameworkElementExtensions"/> that need no live element. The trim smoke tests check the refresh itself.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class FrameworkElementExtensionsTests
{
    [TestMethod]
    [DataRow(ElementTheme.Light, ElementTheme.Dark)]
    [DataRow(ElementTheme.Dark, ElementTheme.Light)]
    public void Opposite_ReturnsTheOtherTheme(ElementTheme theme, ElementTheme expected) =>
        Assert.AreEqual(expected, theme.Opposite());
}
