using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Events;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.UI.Maui.Services;

// A dialog shown through the service is pushed onto the native modal stack of a real MAUI application (no platform
// handlers). Its window, DI scope and event wiring are real; the dialog view model is a double.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class DialogServiceModalDialogTests
{
    public sealed class Entity;

    public sealed partial class DialogProbeWindow : ISynergy.Framework.UI.Controls.Window;

    private sealed partial class DisposeProbeWindow : ISynergy.Framework.UI.Controls.Window
    {
        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed partial class ScopeProbe : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    private ServiceProvider _provider = null!;
    private Mock<IViewModelDialog<Entity>> _viewModel = null!;
    private DialogService _service = null!;
    private ScopeProbe? _scopeProbe;

    [TestInitialize]
    public void Setup()
    {
        _viewModel = new Mock<IViewModelDialog<Entity>>();
        _viewModel.SetupProperty(x => x.Title, "Dialog");

        var settings = new Mock<ILocalSettings>();
        settings.SetupGet(x => x.Language).Returns("en-US");

        var services = new ServiceCollection();
        services.AddScoped<ScopeProbe>(_ => _scopeProbe = new ScopeProbe());
        services.AddScoped(sp =>
        {
            // Resolving the probe with the view model ties its disposal to the scope that owns the view model.
            _ = sp.GetRequiredService<ScopeProbe>();
            return _viewModel.Object;
        });
        services.AddTransient<DialogProbeWindow>();
        _provider = services.BuildServiceProvider();

        _service = new DialogService(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            settings.Object,
            Mock.Of<IExceptionHandlerService>(),
            Mock.Of<ILanguageService>(),
            Mock.Of<ILogger<DialogService>>());
    }

    [TestCleanup]
    public void Cleanup() => _provider.Dispose();

    private static TestMauiApplication CreateApplication(out ContentPage root)
    {
        ContentPage? page = null;
        TestMauiApplication? application = null;
        WinUiTestHost.Run(() =>
        {
            page = new ContentPage();
            application = new TestMauiApplication(page);
        });
        root = page!;
        return application!;
    }

    private async Task ShowDialogOnUiThreadAsync(Func<Entity, Task>? submitted = null, Func<Task>? cancelled = null, Func<Task>? closed = null)
    {
        Task? shown = null;
        WinUiTestHost.Run(() => shown = _service.ShowDialogAsync<DialogProbeWindow, IViewModelDialog<Entity>, Entity>(
            submitted ?? (_ => Task.CompletedTask), cancelled, closed));
        await shown!;
    }

    private static T OnUiThread<T>(Func<T> read)
    {
        T result = default!;
        WinUiTestHost.Run(() => result = read());
        return result;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);

        while (!condition() && DateTime.UtcNow < deadline)
            await Task.Delay(20);

        Assert.IsTrue(condition(), "The condition was not met within 5 seconds.");
    }

    [TestMethod]
    public async Task ShowDialogAsync_WindowViewModelAndEntityType_PushesTheDialogAndInitializesItsViewModel()
    {
        using var application = CreateApplication(out var root);

        await ShowDialogOnUiThreadAsync();

        var modal = OnUiThread(() => root.Navigation.ModalStack.SingleOrDefault());
        Assert.IsInstanceOfType<DialogProbeWindow>(modal);
        Assert.AreSame(_viewModel.Object, ((DialogProbeWindow)modal!).ViewModel);
        _viewModel.Verify(x => x.InitializeAsync(), Times.Once);
    }

    [TestMethod]
    public async Task ShowDialogAsync_ViewModelClosed_ReleasesTheWindowAndDisposesTheDialogScope()
    {
        using var application = CreateApplication(out var root);
        var closedCallbacks = 0;
        await ShowDialogOnUiThreadAsync(closed: () =>
        {
            closedCallbacks++;
            return Task.CompletedTask;
        });
        var window = (DialogProbeWindow)OnUiThread(() => root.Navigation.ModalStack.Single());
        var scopeProbe = _scopeProbe!;

        WinUiTestHost.Run(() => _viewModel.Raise(x => x.Closed += null, EventArgs.Empty));

        Assert.IsTrue(scopeProbe.IsDisposed);
        Assert.IsNull(OnUiThread(() => window.BindingContext));
        await WaitUntilAsync(() => closedCallbacks == 1);
    }

    [TestMethod]
    public async Task ShowDialogAsync_ViewModelClosedAfterTheMainWindowIsGone_StillDisposesTheWindow()
    {
        using var application = CreateApplication(out _);
        using var window = OnUiThread(() => new DisposeProbeWindow());
        Task? shown = null;
        WinUiTestHost.Run(() => shown = _service.ShowDialogAsync(window, _viewModel.Object));
        await shown!;

        WinUiTestHost.Run(() => ((Microsoft.Maui.IWindow)application.Windows[0]).Destroying());
        Assert.AreEqual(0, OnUiThread(() => application.Windows.Count));

        WinUiTestHost.Run(() => _viewModel.Raise(x => x.Closed += null, EventArgs.Empty));

        await WaitUntilAsync(() => window.IsDisposed);
    }

    [TestMethod]
    public async Task ShowDialogAsync_ViewModelSubmitted_PassesTheResultToTheSubmittedHandler()
    {
        using var application = CreateApplication(out _);
        var result = new Entity();
        Entity? received = null;
        await ShowDialogOnUiThreadAsync(submitted: e =>
        {
            received = e;
            return Task.CompletedTask;
        });

        WinUiTestHost.Run(() => _viewModel.Raise(x => x.Submitted += null, new SubmitEventArgs<Entity>(result)));

        await WaitUntilAsync(() => received is not null);
        Assert.AreSame(result, received);
    }

    [TestMethod]
    public async Task ShowDialogAsync_ViewModelCancelled_InvokesTheCancelledHandler()
    {
        using var application = CreateApplication(out _);
        var cancelled = 0;
        await ShowDialogOnUiThreadAsync(cancelled: () =>
        {
            cancelled++;
            return Task.CompletedTask;
        });

        WinUiTestHost.Run(() => _viewModel.Raise(x => x.Cancelled += null, EventArgs.Empty));

        await WaitUntilAsync(() => cancelled == 1);
    }

    // Shows a dialog whose view model closes like a real one: closing it raises Closed.
    private async Task<(DialogProbeWindow Window, Mock<IViewModelDialog<Entity>> ViewModel)> ShowClosableDialogAsync()
    {
        var viewModel = new Mock<IViewModelDialog<Entity>>();
        viewModel.Setup(x => x.CloseAsync()).Returns(() =>
        {
            viewModel.Raise(x => x.Closed += null, EventArgs.Empty);
            return Task.CompletedTask;
        });
        DialogProbeWindow? window = null;
        Task? shown = null;
        WinUiTestHost.Run(() =>
        {
            window = new DialogProbeWindow();
            shown = _service.ShowDialogAsync(window, viewModel.Object);
        });
        await shown!;
        return (window!, viewModel);
    }

    private static Page[] ModalStack(Page root) => OnUiThread(() => root.Navigation.ModalStack.ToArray());

    [TestMethod]
    public async Task ShowDialogAsync_WhileAnotherDialogIsOpen_KeepsBothOpen()
    {
        using var application = CreateApplication(out var root);
        var first = await ShowClosableDialogAsync();

        var second = await ShowClosableDialogAsync();

        Assert.AreSequenceEqual(new Page[] { first.Window, second.Window }, ModalStack(root));
        first.ViewModel.Verify(x => x.CloseAsync(), Times.Never);
        Assert.AreSame(first.ViewModel.Object, OnUiThread(() => first.Window.ViewModel));
    }

    [TestMethod]
    public async Task ViewModelClosed_DialogOnTopOfAnother_ClosesOnlyThatDialog()
    {
        using var application = CreateApplication(out var root);
        var first = await ShowClosableDialogAsync();
        var second = await ShowClosableDialogAsync();

        WinUiTestHost.Run(() => _ = second.ViewModel.Object.CloseAsync());

        await WaitUntilAsync(() => ModalStack(root).Length < 2);
        Assert.AreSequenceEqual(new Page[] { first.Window }, ModalStack(root));
        first.ViewModel.Verify(x => x.CloseAsync(), Times.Never);
    }

    // The platform can dismiss a dialog itself, for example with a swipe. The view model then closes afterwards.
    [TestMethod]
    public async Task PopModalAsync_DialogOnTopOfAnother_ClosesOnlyThatDialog()
    {
        using var application = CreateApplication(out var root);
        var first = await ShowClosableDialogAsync();
        var second = await ShowClosableDialogAsync();

        WinUiTestHost.Run(() => _ = root.Navigation.PopModalAsync(false));

        await WaitUntilAsync(() => second.ViewModel.Invocations.Any(i => i.Method.Name == nameof(IViewModel.CloseAsync)));
        Assert.AreSequenceEqual(new Page[] { first.Window }, ModalStack(root));
        first.ViewModel.Verify(x => x.CloseAsync(), Times.Never);
    }

    // A dialog that opens the next one when it is submitted closes below that next one.
    [TestMethod]
    public async Task ViewModelClosed_DialogBelowAnother_IsRemovedOnceTheOtherCloses()
    {
        using var application = CreateApplication(out var root);
        var first = await ShowClosableDialogAsync();
        var second = await ShowClosableDialogAsync();

        WinUiTestHost.Run(() => _ = first.ViewModel.Object.CloseAsync());

        Assert.AreSame(second.Window, ModalStack(root)[^1]);
        Assert.AreEqual(0d, OnUiThread(() => first.Window.Opacity));
        second.ViewModel.Verify(x => x.CloseAsync(), Times.Never);

        WinUiTestHost.Run(() => _ = second.ViewModel.Object.CloseAsync());

        await WaitUntilAsync(() => ModalStack(root).Length == 0);
    }
}
