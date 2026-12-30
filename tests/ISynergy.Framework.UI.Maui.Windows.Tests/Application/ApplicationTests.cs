using ISynergy.Framework.Mvvm.Commands;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.UI.Maui;

// Unhandled exceptions go to the exception handler service, which shows a message. Once the main window is gone they are
// only logged, because nothing can be shown anymore.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class ApplicationTests
{
    private static void RaiseAllExceptions(FrameworkApplicationFixture fixture)
    {
        var unobserved = new UnobservedTaskExceptionEventArgs(new AggregateException(new InvalidOperationException("Task")));

        fixture.Application.TaskScheduler_UnobservedTaskException(null, unobserved);
        fixture.Application.CurrentDomain_UnhandledException(null, new UnhandledExceptionEventArgs(new InvalidOperationException("Domain"), false));
        ExecuteFailingCommand();

        Assert.IsTrue(unobserved.Observed);
    }

    private static void ExecuteFailingCommand() =>
        new RelayCommand(() => throw new InvalidOperationException("Command")).Execute(null);

    private static void VerifyHandled(FrameworkApplicationFixture fixture, int count) =>
        fixture.ExceptionHandler.Verify(x => x.HandleException(It.IsAny<Exception>()), Times.Exactly(count));

    [TestMethod]
    public void UnhandledExceptions_MainWindowIsOpen_GoToTheExceptionHandler() => WinUiTestHost.Run(() =>
    {
        using var fixture = new FrameworkApplicationFixture();

        RaiseAllExceptions(fixture);

        VerifyHandled(fixture, 3);
        Assert.AreEqual(0, fixture.CountLogEntries(LogLevel.Critical));
    });

    [TestMethod]
    public void UnhandledExceptions_MainWindowIsDestroyed_AreOnlyLogged() => WinUiTestHost.Run(() =>
    {
        using var fixture = new FrameworkApplicationFixture();
        ((Microsoft.Maui.IWindow)fixture.Window).Destroying();

        RaiseAllExceptions(fixture);

        VerifyHandled(fixture, 0);
        Assert.AreEqual(3, fixture.CountLogEntries(LogLevel.Critical));
    });

    [TestMethod]
    public void UnhandledExceptions_NewMainWindow_GoToTheExceptionHandlerAgain() => WinUiTestHost.Run(() =>
    {
        using var fixture = new FrameworkApplicationFixture();
        ((Microsoft.Maui.IWindow)fixture.Window).Destroying();
        fixture.CreateWindow();

        RaiseAllExceptions(fixture);

        VerifyHandled(fixture, 3);
        Assert.AreEqual(0, fixture.CountLogEntries(LogLevel.Critical));
    });

    [TestMethod]
    public void Destroying_WindowThatIsNoLongerTheMainWindow_IsIgnored() => WinUiTestHost.Run(() =>
    {
        using var fixture = new FrameworkApplicationFixture();
        var oldWindow = fixture.Window;
        fixture.CreateWindow();
        ((Microsoft.Maui.IWindow)oldWindow).Destroying();

        RaiseAllExceptions(fixture);

        VerifyHandled(fixture, 3);
    });

    [TestMethod]
    public void Dispose_CommandFailsAndWindowIsDestroyedAfterwards_AreIgnored() => WinUiTestHost.Run(() =>
    {
        using var fixture = new FrameworkApplicationFixture();
        fixture.Application.Dispose();

        ExecuteFailingCommand();
        VerifyHandled(fixture, 0);

        // The window is no longer watched, so its end does not switch the handlers to logging.
        ((Microsoft.Maui.IWindow)fixture.Window).Destroying();
        fixture.Application.CurrentDomain_UnhandledException(null, new UnhandledExceptionEventArgs(new InvalidOperationException("Domain"), false));
        VerifyHandled(fixture, 1);
    });
}
