using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using Microsoft.Maui.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.UI.Maui.Extensions;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class MauiAppBuilderExtensionsTests
{
    [TestMethod]
    public void UseMauiAppForCurrentHead_Builder_ReturnsTheSameBuilder() => WinUiTestHost.Run(() =>
    {
        var builder = MauiApp.CreateBuilder();

        var result = builder.UseMauiAppForCurrentHead<SmokeHostApplication>();

        Assert.AreSame(builder, result);
    });
}
