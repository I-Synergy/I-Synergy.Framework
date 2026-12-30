using ISynergy.Framework.UI.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Runtime.InteropServices;
using System.Threading;

namespace ISynergy.Framework.UI.Maui.Platforms.Windows;

// The user closes the main window while a dialog is open. The native window is real and gets the WM_CLOSE that the close
// button sends, so these tests also show that WM_CLOSE raises AppWindow.Closing.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class ApplicationClosingTests
{
    private const uint WM_CLOSE = 0x0010;

    /// <summary>
    /// Connects the MAUI window to a native window without the rest of the MAUI platform.
    /// </summary>
    private sealed partial class NativeWindowHandler(Microsoft.UI.Xaml.Window nativeWindow) : IElementHandler
    {
        public object? PlatformView { get; private set; } = nativeWindow;

        public IElement? VirtualView { get; private set; }

        public IMauiContext? MauiContext => null;

        public void SetMauiContext(IMauiContext mauiContext)
        {
            // There is no MAUI context without the platform.
        }

        public void SetVirtualView(IElement view) => VirtualView = view;

        public void UpdateValue(string property)
        {
            // The native window does not show any MAUI property.
        }

        public void Invoke(string command, object? args = null)
        {
            // No command is needed to close a window.
        }

        public void DisconnectHandler()
        {
            var view = VirtualView;
            VirtualView = null;
            PlatformView = null;

            // As ElementHandler does.
            if (view is not null && ReferenceEquals(view.Handler, this))
                view.Handler = null;
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    /// <summary>
    /// args.Cancel of every Closing event, as seen by a handler that runs after the one of the framework.
    /// </summary>
    private readonly List<bool> _closings = [];

    private SynchronizationContext? _previousContext;
    private FrameworkApplicationFixture _fixture = null!;
    private Microsoft.UI.Xaml.Window _nativeWindow = null!;
    private nint _handle;
    private bool _isClosed;

    // An application's own Closing handler that cancels one attempt, before or after the framework's handler.
    private int _attempts;
    private int _vetoedAttempt;
    private bool _vetoBeforeFramework;

    [TestInitialize]
    public void Setup() => WinUiTestHost.Run(() =>
    {
        // Awaits return to the UI thread, as in a real application.
        _previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));

        _nativeWindow = new Microsoft.UI.Xaml.Window();
        _nativeWindow.Closed += OnNativeWindowClosed;
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(_nativeWindow);
        _fixture = new FrameworkApplicationFixture();

        var appWindow = _nativeWindow.GetAppWindow();
        appWindow.Closing += OnClosingBeforeFramework;
        _fixture.Window.Handler = new NativeWindowHandler(_nativeWindow);
        appWindow.Closing += OnClosingAfterFramework;
    });

    [TestCleanup]
    public void Cleanup() => WinUiTestHost.Run(() =>
    {
        try
        {
            if (_nativeWindow is not null && !_isClosed)
                _nativeWindow.Close();
        }
        finally
        {
            _fixture?.Dispose();
            SynchronizationContext.SetSynchronizationContext(_previousContext);
        }
    });

    private void OnNativeWindowClosed(object sender, Microsoft.UI.Xaml.WindowEventArgs args)
    {
        _isClosed = true;

        // As MauiWinUIWindow does.
        if (_fixture is not null)
            ((Microsoft.Maui.IWindow)_fixture.Window).Destroying();
    }

    private void OnClosingBeforeFramework(AppWindow sender, AppWindowClosingEventArgs args)
    {
        _attempts++;

        if (_vetoBeforeFramework && _attempts == _vetoedAttempt)
            args.Cancel = true;
    }

    private void OnClosingAfterFramework(AppWindow sender, AppWindowClosingEventArgs args)
    {
        _closings.Add(args.Cancel);

        if (!_vetoBeforeFramework && _attempts == _vetoedAttempt)
            args.Cancel = true;
    }

    private static T OnUiThread<T>(Func<T> read)
    {
        T result = default!;
        WinUiTestHost.Run(() => result = read());
        return result;
    }

    private void ClickCloseButton() => Assert.IsTrue(PostMessage(_handle, WM_CLOSE, 0, 0));

    private static async Task WaitUntilAsync(Func<bool> condition, string description)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (!OnUiThread(condition))
        {
            Assert.IsLessThan(deadline, DateTime.UtcNow, $"Not within 10 seconds: {description}.");
            await Task.Delay(10);
        }
    }

    private Task WaitUntilClosedAsync() => WaitUntilAsync(() => _isClosed, "the native window is closed");

    private Task WaitForClosingsAsync(int count) => WaitUntilAsync(() => _closings.Count >= count, $"AppWindow.Closing is raised {count} time(s)");

    private void AssertClosings(params bool[] expected) =>
        Assert.AreSequenceEqual(expected, OnUiThread(() => _closings.ToArray()));

    [TestMethod]
    public async Task Closing_NoDialog_ClosesAtOnce()
    {
        ClickCloseButton();

        await WaitUntilClosedAsync();
        AssertClosings(false);
    }

    [TestMethod]
    public async Task Closing_OpenDialog_ClosesTheDialogFirstAndThenTheWindow()
    {
        var viewModel = OnUiThread(() => _fixture.ShowDialog(FrameworkApplicationFixture.RaiseClosed));

        ClickCloseButton();

        await WaitUntilClosedAsync();
        AssertClosings(true, false);
        viewModel.Verify(x => x.CloseAsync(), Times.Once);
        Assert.AreEqual(0, OnUiThread(() => _fixture.Window.Navigation.ModalStack.Count));
    }

    [TestMethod]
    public async Task Closing_DialogDoesNotClose_KeepsTheWindowOpen()
    {
        var viewModel = OnUiThread(() => _fixture.ShowDialog(_ => Task.CompletedTask));

        ClickCloseButton();
        await WaitForClosingsAsync(1);

        // The next attempt asks the view model again and is the only other one.
        ClickCloseButton();
        await WaitForClosingsAsync(2);

        AssertClosings(true, true);
        viewModel.Verify(x => x.CloseAsync(), Times.Exactly(2));
        Assert.IsFalse(OnUiThread(() => _isClosed));
        Assert.AreEqual(1, OnUiThread(() => _fixture.Window.Navigation.ModalStack.Count));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Veto after the framework's handler")]
    [DataRow(true, DisplayName = "Veto before the framework's handler")]
    public async Task Closing_ApplicationCancelsAfterTheDialogsAreClosed_NextAttemptClosesNewDialogs(bool vetoBeforeFramework)
    {
        WinUiTestHost.Run(() =>
        {
            _vetoBeforeFramework = vetoBeforeFramework;
            _vetoedAttempt = 2;
            _fixture.ShowDialog(FrameworkApplicationFixture.RaiseClosed);
        });

        ClickCloseButton();
        await WaitForClosingsAsync(2);
        Assert.IsFalse(OnUiThread(() => _isClosed));

        var viewModel = OnUiThread(() => _fixture.ShowDialog(FrameworkApplicationFixture.RaiseClosed));
        ClickCloseButton();

        await WaitUntilClosedAsync();
        AssertClosings(true, vetoBeforeFramework, true, false);
        viewModel.Verify(x => x.CloseAsync(), Times.Once);
    }

    [TestMethod]
    public async Task Closing_WhileTheDialogIsStillClosing_IsCancelled()
    {
        var answer = new TaskCompletionSource();
        var viewModel = OnUiThread(() => _fixture.ShowDialog(async dialog =>
        {
            await answer.Task;
            await FrameworkApplicationFixture.RaiseClosed(dialog);
        }));

        ClickCloseButton();
        await WaitForClosingsAsync(1);
        ClickCloseButton();
        await WaitForClosingsAsync(2);
        AssertClosings(true, true);
        viewModel.Verify(x => x.CloseAsync(), Times.Once);

        answer.SetResult();

        await WaitUntilClosedAsync();
        AssertClosings(true, true, false);
    }

    [TestMethod]
    public async Task Closing_WindowIsClosedByCodeInTheMeantime_LogsTheFailure()
    {
        var answer = new TaskCompletionSource();
        OnUiThread(() => _fixture.ShowDialog(_ => answer.Task));

        ClickCloseButton();
        await WaitForClosingsAsync(1);
        WinUiTestHost.Run(_nativeWindow.Close);
        await WaitUntilClosedAsync();

        // The view model fails, so the dialog is popped and the framework tries to close the window that is already gone.
        answer.SetException(new InvalidOperationException("Close failed"));

        await WaitUntilAsync(() => _fixture.HasLogEntry(LogLevel.Error, "could not be closed"), "the failure is logged");
        AssertClosings(true);
    }

    [TestMethod]
    public async Task Closing_ApplicationIsDisposed_IsNoLongerHandled()
    {
        var viewModel = OnUiThread(() => _fixture.ShowDialog(_ => Task.CompletedTask));
        WinUiTestHost.Run(_fixture.Application.Dispose);

        ClickCloseButton();

        await WaitUntilClosedAsync();
        AssertClosings(false);
        viewModel.Verify(x => x.CloseAsync(), Times.Never);
    }
}
