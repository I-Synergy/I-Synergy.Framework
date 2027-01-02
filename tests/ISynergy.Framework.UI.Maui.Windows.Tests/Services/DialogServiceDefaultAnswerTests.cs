using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Enumerations;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Threading;
using NativeButton = Microsoft.UI.Xaml.Controls.Button;
using NativeDialog = Microsoft.UI.Xaml.Controls.ContentDialog;
using NativeDialogButton = Microsoft.UI.Xaml.Controls.ContentDialogButton;

namespace ISynergy.Framework.UI.Maui.Services;

// A question with a default answer is shown in a real native window, and answered by pressing the default button.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class DialogServiceDefaultAnswerTests
{
    public TestContext TestContext { get; set; } = null!;

    private SynchronizationContext? _previousContext;
    private TestMauiApplication _application = null!;
    private Microsoft.UI.Xaml.Window? _nativeWindow;
    private Microsoft.UI.Xaml.Controls.Grid _root = null!;
    private DialogService _service = null!;

    [TestInitialize]
    public void Setup() => WinUiTestHost.Run(() =>
    {
        // Awaits return to the UI thread, as in a real application.
        _previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));

        _application = new TestMauiApplication(new ContentPage());

        var language = new Mock<ILanguageService>();
        language.Setup(x => x.GetString(It.IsAny<string>())).Returns<string>(key => key);

        _service = new DialogService(
            Mock.Of<IServiceScopeFactory>(),
            Mock.Of<ILocalSettings>(),
            Mock.Of<IExceptionHandlerService>(),
            language.Object);
    });

    [TestCleanup]
    public void Cleanup() => WinUiTestHost.Run(() =>
    {
        _nativeWindow?.Close();
        _service?.Dispose();
        _application?.Dispose();
        SynchronizationContext.SetSynchronizationContext(_previousContext);
    });

    [TestMethod]
    [DataRow(MessageBoxButtons.YesNo, MessageBoxResults.No, NativeDialogButton.Secondary)]
    [DataRow(MessageBoxButtons.YesNo, MessageBoxResults.Yes, NativeDialogButton.Primary)]
    [DataRow(MessageBoxButtons.OKCancel, MessageBoxResults.Cancel, NativeDialogButton.Secondary)]
    public async Task ShowMessageAsync_DefaultButtonGivesTheDefaultAnswer(
        MessageBoxButtons buttons,
        MessageBoxResults defaultResult,
        NativeDialogButton expectedButton)
    {
        WinUiTestHost.Run(() =>
        {
            _root = new Microsoft.UI.Xaml.Controls.Grid();
            _nativeWindow = new Microsoft.UI.Xaml.Window { Content = _root };

            var handler = new Mock<IElementHandler>();
            handler.SetupGet(x => x.PlatformView).Returns(_nativeWindow);
            _application.Windows[0].Handler = handler.Object;

            _nativeWindow.Activate();
        });
        await WaitUntilAsync(() => _root.IsLoaded);

        Task<MessageBoxResults>? answer = null;
        WinUiTestHost.Run(() => answer = _service.ShowMessageAsync("message", "title", buttons, defaultResult));
        await WaitUntilAsync(() => FindButton($"{expectedButton}Button") is not null);

        WinUiTestHost.Run(() =>
        {
            Assert.AreEqual(expectedButton, FindDialog()!.DefaultButton);
            new ButtonAutomationPeer(FindButton($"{expectedButton}Button")).Invoke();
        });

        Assert.AreEqual(defaultResult, await answer!.WaitAsync(TimeSpan.FromSeconds(10), TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ShowMessageAsync_WithDefaultAndNoNativeWindow_ReturnsNone()
    {
        Task<MessageBoxResults>? answer = null;
        WinUiTestHost.Run(() => answer = _service.ShowMessageAsync("message", "title", MessageBoxButtons.YesNo, MessageBoxResults.No));

        Assert.AreEqual(MessageBoxResults.None, await answer!.WaitAsync(TimeSpan.FromSeconds(10), TestContext.CancellationToken));
    }

    private NativeDialog? FindDialog() =>
        VisualTreeHelper.GetOpenPopupsForXamlRoot(_root.XamlRoot).Select(x => x.Child).OfType<NativeDialog>().FirstOrDefault();

    private NativeButton? FindButton(string name) =>
        FindDialog() is { } dialog ? Descendants(dialog).OfType<NativeButton>().FirstOrDefault(x => x.Name == name) : null;

    private static IEnumerable<Microsoft.UI.Xaml.DependencyObject> Descendants(Microsoft.UI.Xaml.DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;

            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }

    private async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        var met = false;

        while (!met && DateTime.UtcNow < deadline)
        {
            WinUiTestHost.Run(() => met = condition());

            if (!met)
                await Task.Delay(20, TestContext.CancellationToken);
        }

        Assert.IsTrue(met, "The condition was not met within 10 seconds.");
    }
}
