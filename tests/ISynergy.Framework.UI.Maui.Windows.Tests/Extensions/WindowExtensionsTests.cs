using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.UI.Extensions;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.UI.Maui.Extensions;

// The modal pages are on the modal stack of a real MAUI application (no platform handlers). Dialogs are shown through the
// real DialogService; their view models are doubles.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class WindowExtensionsTests
{
    public sealed class Entity;

    public sealed partial class DialogProbeWindow : ISynergy.Framework.UI.Controls.Window;

    private readonly Queue<IViewModelDialog<Entity>> _viewModels = new();
    private ServiceProvider _provider = null!;
    private DialogService _service = null!;
    private TestMauiApplication _application = null!;
    private Microsoft.Maui.Controls.Window _window = null!;

    [TestInitialize]
    public void Setup()
    {
        var settings = new Mock<ILocalSettings>();
        settings.SetupGet(x => x.Language).Returns("en-US");

        var services = new ServiceCollection();
        services.AddScoped(_ => _viewModels.Dequeue());
        services.AddTransient<DialogProbeWindow>();
        _provider = services.BuildServiceProvider();

        _service = new DialogService(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            settings.Object,
            Mock.Of<IExceptionHandlerService>(),
            Mock.Of<ILanguageService>(),
            Mock.Of<ILogger<DialogService>>());

        WinUiTestHost.Run(() =>
        {
            _application = new TestMauiApplication(new ContentPage());
            _window = _application.Windows[0];
        });
    }

    [TestCleanup]
    public void Cleanup()
    {
        WinUiTestHost.Run(_application.Dispose);
        _service.Dispose();
        _provider.Dispose();
    }

    private static async Task<T> OnUiThreadAsync<T>(Func<Task<T>> action)
    {
        Task<T>? task = null;
        WinUiTestHost.Run(() => task = action());
        return await task!.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private Task<bool> CloseModalPagesAsync() =>
        OnUiThreadAsync(() => _window.CloseModalPagesAsync(NullLogger.Instance));

    private Page[] GetModalPages()
    {
        Page[] pages = [];
        WinUiTestHost.Run(() => pages = [.. _window.Navigation.ModalStack]);
        return pages;
    }

    /// <summary>
    /// Shows a dialog whose view model runs <paramref name="onClose"/> in CloseAsync.
    /// </summary>
    private async Task<Mock<IViewModelDialog<Entity>>> ShowDialogAsync(Func<Mock<IViewModelDialog<Entity>>, Task> onClose)
    {
        var viewModel = new Mock<IViewModelDialog<Entity>>();
        viewModel.SetupProperty(x => x.Title, "Dialog");
        viewModel.Setup(x => x.CloseAsync()).Returns(() => onClose(viewModel));
        _viewModels.Enqueue(viewModel.Object);

        await OnUiThreadAsync(async () =>
        {
            await _service.ShowDialogAsync<DialogProbeWindow, IViewModelDialog<Entity>, Entity>(_ => Task.CompletedTask);
            return true;
        });

        return viewModel;
    }

    private Task<ContentPage> PushPageAsync() =>
        OnUiThreadAsync(async () =>
        {
            var page = new ContentPage();
            await _window.Navigation.PushModalAsync(page, false);
            return page;
        });

    private static Task RaiseClosed(Mock<IViewModelDialog<Entity>> viewModel)
    {
        viewModel.Raise(x => x.Closed += null, EventArgs.Empty);
        return Task.CompletedTask;
    }

    [TestMethod]
    public async Task CloseModalPagesAsync_NoModalPages_ReturnsTrue() =>
        Assert.IsTrue(await CloseModalPagesAsync());

    [TestMethod]
    public async Task CloseModalPagesAsync_OneDialog_ClosesItThroughItsViewModel()
    {
        var viewModel = await ShowDialogAsync(RaiseClosed);
        Assert.HasCount(1, GetModalPages());

        Assert.IsTrue(await CloseModalPagesAsync());

        Assert.IsEmpty(GetModalPages());
        viewModel.Verify(x => x.CloseAsync(), Times.Once);
    }

    [TestMethod]
    public async Task CloseModalPagesAsync_DialogOnTopOfAPage_ClosesTheTopPageFirst()
    {
        var page = await PushPageAsync();
        await ShowDialogAsync(RaiseClosed);
        var dialog = GetModalPages().Last();
        var popped = new List<Page>();
        _window.ModalPopped += (_, e) => popped.Add(e.Modal);

        Assert.IsTrue(await CloseModalPagesAsync());

        Assert.IsEmpty(GetModalPages());
        Assert.AreSequenceEqual([dialog, page], popped);
    }

    [TestMethod]
    public async Task CloseModalPagesAsync_DialogOnTopOfADialog_ClosesEachThroughItsOwnViewModel()
    {
        var bottom = await ShowDialogAsync(RaiseClosed);
        var top = await ShowDialogAsync(RaiseClosed);
        var pages = GetModalPages();
        Assert.HasCount(2, pages);
        var popped = new List<Page>();
        _window.ModalPopped += (_, e) => popped.Add(e.Modal);

        Assert.IsTrue(await CloseModalPagesAsync());

        Assert.IsEmpty(GetModalPages());
        Assert.AreSequenceEqual([pages[1], pages[0]], popped);
        top.Verify(x => x.CloseAsync(), Times.Once);
        bottom.Verify(x => x.CloseAsync(), Times.Once);
    }

    [TestMethod]
    public async Task CloseModalPagesAsync_ViewModelDoesNotClose_ReturnsFalseAndKeepsThePagesOpen()
    {
        await PushPageAsync();
        var viewModel = await ShowDialogAsync(_ => Task.CompletedTask);

        Assert.IsFalse(await CloseModalPagesAsync());

        Assert.HasCount(2, GetModalPages());
        viewModel.Verify(x => x.CloseAsync(), Times.Once);
    }

    [TestMethod]
    public async Task CloseModalPagesAsync_ViewModelThrows_PopsTheDialogDirectly()
    {
        await PushPageAsync();
        var viewModel = await ShowDialogAsync(_ => Task.FromException(new InvalidOperationException("Close failed")));

        Assert.IsTrue(await CloseModalPagesAsync());

        Assert.IsEmpty(GetModalPages());
        viewModel.Verify(x => x.CloseAsync(), Times.Once);
    }

    [TestMethod]
    public async Task CloseModalPagesAsync_ModalPoppedIsNotRaised_LogsAWarningAndContinues()
    {
        // Replacing the page of the window empties the modal stack without raising ModalPopped.
        await ShowDialogAsync(_ =>
        {
            _window.Page = new ContentPage();
            return Task.CompletedTask;
        });
        var logger = new Mock<ILogger>();

        Assert.IsTrue(await OnUiThreadAsync(() => _window.CloseModalPagesAsync(logger.Object, TimeSpan.FromMilliseconds(1))));

        Assert.IsEmpty(GetModalPages());
        Assert.AreEqual(LogLevel.Warning, logger.Invocations.Single(x => x.Method.Name == nameof(ILogger.Log)).Arguments[0]);
    }

    [TestMethod]
    public async Task CloseModalPagesAsync_PageWithoutViewModel_PopsIt()
    {
        await PushPageAsync();

        Assert.IsTrue(await CloseModalPagesAsync());

        Assert.IsEmpty(GetModalPages());
    }

    [TestMethod]
    public async Task CloseModalPagesAsync_PopIsCancelled_ReturnsTrueInsteadOfTryingForever()
    {
        await PushPageAsync();
        _window.ModalPopping += (_, e) => e.Cancel = true;

        Assert.IsTrue(await CloseModalPagesAsync());

        Assert.HasCount(1, GetModalPages());
    }
}
