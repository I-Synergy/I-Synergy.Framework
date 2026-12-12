using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Extensions;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using MvvmIView = ISynergy.Framework.Mvvm.Abstractions.IView;

namespace ISynergy.Framework.UI.Maui.Services;

// Modal navigation runs against a real MAUI application and window without platform handlers: the modal stack is the
// native MAUI one, the pages and the DI scopes are real, and the view model is a double.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class NavigationServiceModalTests
{
    public interface IModalProbeViewModel : IViewModel;

    public sealed partial class ModalProbeView : ContentPage, MvvmIView
    {
        public IViewModel ViewModel { get; set; } = null!;

        public void Dispose()
        {
        }
    }

    private sealed partial class ScopeProbe : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    private sealed partial class TestNavigationService(
        IExceptionHandlerService exceptionHandler,
        ICommonServices commonServices,
        ILocalSettings localSettings,
        IServiceScopeFactory scopeFactory,
        ILogger<NavigationService> logger)
        : NavigationService(exceptionHandler, commonServices, localSettings, scopeFactory, logger)
    {
        public void Detach(MvvmIView view) => DetachFrameView(view);
    }

    private ServiceProvider _provider = null!;
    private Mock<IModalProbeViewModel> _viewModel = null!;
    private TestNavigationService _service = null!;
    private ScopeProbe? _lastScopeProbe;

    [TestInitialize]
    public void Setup()
    {
        ViewModelExtensions.RegisterViewType(typeof(ModalProbeView));

        _viewModel = new Mock<IModalProbeViewModel>();
        _viewModel.SetupProperty(x => x.Parameter);

        var settings = new Mock<ILocalSettings>();
        settings.SetupGet(x => x.Language).Returns("en-US");

        var services = new ServiceCollection();
        services.AddTransient<ModalProbeView>();
        services.AddScoped<ScopeProbe>(_ => _lastScopeProbe = new ScopeProbe());
        services.AddScoped<IModalProbeViewModel>(sp =>
        {
            // Resolving the probe with the view model ties its disposal to the scope that owns the view model.
            _ = sp.GetRequiredService<ScopeProbe>();
            return _viewModel.Object;
        });
        services.AddSingleton(settings.Object);
        _provider = services.BuildServiceProvider();

        _service = new TestNavigationService(
            Mock.Of<IExceptionHandlerService>(),
            Mock.Of<ICommonServices>(),
            settings.Object,
            _provider.GetRequiredService<IServiceScopeFactory>(),
            Mock.Of<ILogger<NavigationService>>());
    }

    [TestCleanup]
    public void Cleanup() => _provider.Dispose();

    private static TestMauiApplication CreateApplication(out NavigationPage root)
    {
        NavigationPage? page = null;
        TestMauiApplication? application = null;
        WinUiTestHost.Run(() =>
        {
            page = new NavigationPage(new ContentPage());
            application = new TestMauiApplication(page);
        });
        root = page!;
        return application!;
    }

    private async Task NavigateModalOnUiThreadAsync()
    {
        Task? navigation = null;
        WinUiTestHost.Run(() => navigation = _service.NavigateModalAsync<IModalProbeViewModel>());
        await navigation!;
    }

    private static T OnUiThread<T>(Func<T> read)
    {
        T result = default!;
        WinUiTestHost.Run(() => result = read());
        return result;
    }

    [TestMethod]
    public async Task NavigateModalAsync_NavigationPageRoot_PushesTheViewOntoTheModalStack()
    {
        using var application = CreateApplication(out var root);

        await NavigateModalOnUiThreadAsync();

        var modal = OnUiThread(() => root.Navigation.ModalStack.SingleOrDefault());
        Assert.IsInstanceOfType<ModalProbeView>(modal);
        Assert.AreSame(_viewModel.Object, ((ModalProbeView)modal!).ViewModel);
        _viewModel.Verify(x => x.InitializeAsync(), Times.Once);
    }

    [TestMethod]
    public async Task CanGoBack_ModalOpen_IsTrue()
    {
        using var application = CreateApplication(out _);

        await NavigateModalOnUiThreadAsync();

        Assert.IsTrue(OnUiThread(() => _service.CanGoBack));
    }

    [TestMethod]
    public void CanGoBack_NoModalAndEmptyBackStack_IsFalse()
    {
        using var application = CreateApplication(out _);

        Assert.IsFalse(OnUiThread(() => _service.CanGoBack));
    }

    [TestMethod]
    public async Task GoBackAsync_ModalOpen_PopsTheModalAndDisposesItsScope()
    {
        using var application = CreateApplication(out var root);
        await NavigateModalOnUiThreadAsync();
        var scopeProbe = _lastScopeProbe!;
        var modal = (ModalProbeView)OnUiThread(() => root.Navigation.ModalStack.Single());
        var raised = 0;
        _service.BackStackChanged += (_, _) => raised++;

        Task? goBack = null;
        WinUiTestHost.Run(() => goBack = _service.GoBackAsync());
        await goBack!;

        Assert.IsEmpty(OnUiThread(() => root.Navigation.ModalStack));
        Assert.IsTrue(scopeProbe.IsDisposed);
        Assert.IsNull(OnUiThread(() => modal.BindingContext));
        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public async Task Dispose_ModalOpen_DisposesTheScopeOfTheModal()
    {
        using var application = CreateApplication(out _);
        await NavigateModalOnUiThreadAsync();
        var scopeProbe = _lastScopeProbe!;

        WinUiTestHost.Run(_service.Dispose);

        Assert.IsTrue(scopeProbe.IsDisposed);
    }

    [TestMethod]
    public void GoBackAsync_WithoutAMainPage_ThrowsInvalidOperationException()
    {
        Task? goBack = null;
        WinUiTestHost.Run(() => goBack = _service.GoBackAsync());

        Assert.IsTrue(goBack!.IsFaulted);
        Assert.IsInstanceOfType<InvalidOperationException>(goBack.Exception!.GetBaseException());
    }

    [TestMethod]
    public void DetachFrameView_PageView_ClearsTheBindingContext()
    {
        var page = OnUiThread(() => new ModalProbeView { BindingContext = new object() });

        _service.Detach(page);

        Assert.IsNull(OnUiThread(() => page.BindingContext));
    }

    [TestMethod]
    public void DetachFrameView_ViewThatIsNotAPage_LeavesTheViewUntouched()
    {
        var view = new Mock<MvvmIView>();

        _service.Detach(view.Object);

        view.VerifyNoOtherCalls();
    }
}
