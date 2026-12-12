using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.UI.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.UI.Maui.Controls;

// The indicator mirrors the application's busy service: it is visible only while busy and shows the busy message.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class BusyIndicatorTests
{
    private sealed partial class Fixture : IDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly PlatformApplicationScope _application;

        public Fixture()
        {
            var language = new Mock<ILanguageService>();
            language.Setup(x => x.GetString(It.IsAny<string>())).Returns<string>(key => key);
            BusyService = new BusyService(language.Object);

            _provider = new ServiceCollection().AddSingleton<IBusyService>(BusyService).BuildServiceProvider();
            _application = new PlatformApplicationScope(_provider);
        }

        public BusyService BusyService { get; }

        public void Dispose()
        {
            _application.Dispose();
            _provider.Dispose();
        }
    }

    [TestMethod]
    public void Constructor_BusyServiceIdle_IsHidden() => WinUiTestHost.Run(() =>
    {
        using var fixture = new Fixture();

        var indicator = new BusyIndicator();

        Assert.IsFalse(indicator.IsVisible);
    });

    [TestMethod]
    public void IsVisible_BusyServiceStartsAndStops_FollowsIsBusy() => WinUiTestHost.Run(() =>
    {
        using var fixture = new Fixture();
        var indicator = new BusyIndicator();

        fixture.BusyService.StartBusy("Saving");
        var visibleWhileBusy = indicator.IsVisible;
        fixture.BusyService.StopBusy();

        Assert.IsTrue(visibleWhileBusy);
        Assert.IsFalse(indicator.IsVisible);
    });

    [TestMethod]
    public void Message_BusyServiceStarts_ShowsTheBusyMessage() => WinUiTestHost.Run(() =>
    {
        using var fixture = new Fixture();
        var indicator = new BusyIndicator();

        fixture.BusyService.StartBusy("Saving");

        Assert.AreEqual("Saving", indicator.Message);
    });

    [TestMethod]
    public void IsRunning_BusyServiceStarts_ActivityIndicatorRuns() => WinUiTestHost.Run(() =>
    {
        using var fixture = new Fixture();
        var indicator = new BusyIndicator();

        fixture.BusyService.StartBusy();

        Assert.IsTrue(indicator.IsRunning);
    });

    [TestMethod]
    public void Message_BusyMessageUpdated_FollowsTheService() => WinUiTestHost.Run(() =>
    {
        using var fixture = new Fixture();
        var indicator = new BusyIndicator();
        fixture.BusyService.StartBusy("Saving");

        fixture.BusyService.UpdateMessage("Almost done");

        Assert.AreEqual("Almost done", indicator.Message);
    });

    [TestMethod]
    public void Spacing_Set_IsReturned() => WinUiTestHost.Run(() =>
    {
        using var fixture = new Fixture();
        var indicator = new BusyIndicator { Spacing = 24 };

        Assert.AreEqual(24, indicator.Spacing);
    });

    [TestMethod]
    public void Orientation_Set_IsReturned() => WinUiTestHost.Run(() =>
    {
        using var fixture = new Fixture();
        var indicator = new BusyIndicator { Orientation = StackOrientation.Horizontal };

        Assert.AreEqual(StackOrientation.Horizontal, indicator.Orientation);
    });

    [TestMethod]
    public void IndicatorColor_Set_IsReturned() => WinUiTestHost.Run(() =>
    {
        using var fixture = new Fixture();
        var indicator = new BusyIndicator { IndicatorColor = Colors.Red };

        Assert.AreEqual(Colors.Red, indicator.IndicatorColor);
    });
}
