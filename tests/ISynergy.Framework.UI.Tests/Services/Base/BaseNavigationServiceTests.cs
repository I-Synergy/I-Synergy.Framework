using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace ISynergy.Framework.UI.Services.Base;

/// <summary>
/// Tests for <see cref="BaseNavigationService"/> back navigation: the view leaving a frame must be
/// detached from its view model before the frame's scope (which owns the view model) is disposed,
/// and a restored view must be bound again.
/// </summary>
[TestClass]
public class BaseNavigationServiceTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task GoBackAsync_ViewLeavingFrame_DetachedBeforeScopeDisposed()
    {
        var service = new TestNavigationService();

        await service.NavigateAsync<FirstNavigationViewModel>(null!);
        await service.NavigateAsync<SecondNavigationViewModel>(null!);

        await service.GoBackAsync();

        CollectionAssert.Contains(service.Recorder.Disposals, "SecondNavigationViewModel disposed, bound=False");
        CollectionAssert.DoesNotContain(service.Recorder.Disposals, "SecondNavigationViewModel disposed, bound=True");
    }

    [TestMethod]
    public async Task GoBackAsync_PreviousFrameRestored_ViewBoundToViewModelAgain()
    {
        var service = new TestNavigationService();

        await service.NavigateAsync<FirstNavigationViewModel>(null!);
        await service.NavigateAsync<SecondNavigationViewModel>(null!);

        await service.GoBackAsync();

        var restored = Assert.IsInstanceOfType<FakeView>(service.Host.Content);
        Assert.IsInstanceOfType<FirstNavigationViewModel>(restored.ViewModel);
        Assert.IsTrue(restored.IsBound);
    }

    [TestMethod]
    public async Task GoBackAsync_LoadPendingOnDetachedView_DoesNotInitializeOrThrow()
    {
        var service = new TestNavigationService();

        await service.NavigateAsync<FirstNavigationViewModel>(null!);

        // Hold the view load: the second page waits for its view to load.
        var release = new TaskCompletionSource();
        service.Recorder.LoadGate = release.Task;
        var secondNavigation = service.NavigateAsync<SecondNavigationViewModel>(null!);

        // Navigate back while the second page is still waiting. The first page's own load waits on the same gate.
        var backNavigation = service.GoBackAsync();

        release.SetResult();

        // The pending continuation of the second page must neither throw nor initialize its detached view model.
        await secondNavigation;
        await backNavigation;

        var second = service.Recorder.ViewModels.OfType<SecondNavigationViewModel>().Single();
        Assert.AreEqual(0, second.InitializeCalls, "A view model whose view was detached must not be initialized.");

        // First page: initialized on its first navigation, and again when navigating back to it.
        var first = service.Recorder.ViewModels.OfType<FirstNavigationViewModel>().Single();
        Assert.AreEqual(2, first.InitializeCalls, "The restored page must be initialized once more.");
    }

    [TestMethod]
    public async Task InitializeViewAndViewModel_UnrelatedViewLoadedMeanwhile_StillInitializesDisplayedPage()
    {
        var service = new TestNavigationService();

        // The frame page waits for its view to load.
        var release = new TaskCompletionSource();
        service.Recorder.LoadGate = release.Task;
        var frameNavigation = service.NavigateAsync<FirstNavigationViewModel>(null!);

        // An unrelated view (for example a modal page) is initialized while the frame page still waits.
        var unrelatedView = new FakeView(new SecondNavigationViewModel(service.Recorder.CommonServices));
        var unrelatedInitialization = service.InitializeViewAsync(unrelatedView);

        release.SetResult();

        await unrelatedInitialization;
        await frameNavigation;

        // The frame page is still displayed and bound, so its view model must be initialized.
        var first = service.Recorder.ViewModels.OfType<FirstNavigationViewModel>().Single();
        Assert.AreEqual(1, first.InitializeCalls, "An unrelated load must not cancel the displayed page's initialization.");
        Assert.IsNotNull(service.Host.Content);
    }

    #region Test doubles

    public abstract class NavigationTestViewModel : ViewModel
    {
        protected NavigationTestViewModel(ICommonServices commonServices)
            : base(commonServices, new Mock<ILogger<ViewModel>>().Object) { }

        /// <summary>Number of times the navigation initialized this view model.</summary>
        public int InitializeCalls { get; private set; }

        public override Task InitializeAsync()
        {
            InitializeCalls++;
            IsInitialized = true;
            return Task.CompletedTask;
        }
    }

    public sealed class FirstNavigationViewModel : NavigationTestViewModel
    {
        public FirstNavigationViewModel(ICommonServices commonServices)
            : base(commonServices) { }
    }

    public sealed class SecondNavigationViewModel : NavigationTestViewModel
    {
        public SecondNavigationViewModel(ICommonServices commonServices)
            : base(commonServices) { }
    }

    private sealed class FakeHost
    {
        public object? Content { get; set; }
    }

    private sealed class FakeView : IView
    {
        public FakeView(IViewModel viewModel)
        {
            ViewModel = viewModel;
            IsBound = true;
        }

        public IViewModel ViewModel { get; set; } = null!;

        public bool IsEnabled { get; set; } = true;

        /// <summary>Mirrors a head's binding context: true while bindings write into the view model.</summary>
        public bool IsBound { get; set; }

        public void Dispose()
        {
        }
    }

    private sealed class Recorder
    {
        public ICommonServices CommonServices { get; } = CreateCommonServices();

        public List<string> Disposals { get; } = [];

        public List<FakeView> Views { get; } = [];

        public List<IViewModel> ViewModels { get; } = [];

        /// <summary>Completed by default; a test replaces it to hold view loads pending.</summary>
        public Task LoadGate { get; set; } = Task.CompletedTask;

        public bool IsViewBound(IViewModel viewModel) =>
            Views.Any(view => ReferenceEquals(view.ViewModel, viewModel) && view.IsBound);

        private static ICommonServices CreateCommonServices()
        {
            var commonServices = new Mock<ICommonServices>();
            commonServices.SetupGet(s => s.MessengerService).Returns(new Mock<IMessengerService>().Object);
            return commonServices.Object;
        }
    }

    private sealed class TestServiceProvider(Recorder recorder, Dictionary<Type, IViewModel> resolved) : IServiceProvider
    {
        public object? GetService(Type serviceType)
        {
            if (!typeof(IViewModel).IsAssignableFrom(serviceType))
                return null;

            if (!resolved.TryGetValue(serviceType, out var viewModel))
            {
                viewModel = serviceType == typeof(FirstNavigationViewModel)
                    ? new FirstNavigationViewModel(recorder.CommonServices)
                    : new SecondNavigationViewModel(recorder.CommonServices);
                resolved[serviceType] = viewModel;
                recorder.ViewModels.Add(viewModel);
            }

            return viewModel;
        }
    }

    private sealed class TestScopeFactory(Recorder recorder) : IServiceScopeFactory
    {
        public IServiceScope CreateScope()
        {
            var resolved = new Dictionary<Type, IViewModel>();
            return new ScopeWithProvider(recorder, new TestServiceProvider(recorder, resolved), resolved);
        }
    }

    private sealed class ScopeWithProvider(Recorder recorder, IServiceProvider provider, Dictionary<Type, IViewModel> resolved) : IServiceScope
    {
        public IServiceProvider ServiceProvider { get; } = provider;

        public void Dispose()
        {
            foreach (var viewModel in resolved.Values)
                recorder.Disposals.Add($"{viewModel.GetType().Name} disposed, bound={recorder.IsViewBound(viewModel)}");
        }
    }

    private sealed class TestNavigationService : BaseNavigationService
    {
        public TestNavigationService()
            : this(new Recorder())
        {
        }

        private TestNavigationService(Recorder recorder)
            : base(
                new Mock<IExceptionHandlerService>().Object,
                recorder.CommonServices,
                new Mock<ILocalSettings>().Object,
                new TestScopeFactory(recorder),
                new Mock<ILogger>().Object)
        {
            Recorder = recorder;
        }

        public Recorder Recorder { get; }

        public FakeHost Host { get; } = new();

        protected override object? GetNavigationFrame() => Host;

        protected override object? GetFrameContent(object frame) => ((FakeHost)frame).Content;

        protected override void SetFrameContent(object frame, IView page) => ((FakeHost)frame).Content = page;

        protected override object? GetWindowContent() => null;

        protected override void SetWindowContent(IView page)
        {
        }

        protected override IView CreateView(IServiceProvider serviceProvider, Type viewModelType, IViewModel? viewModel, object? parameter)
        {
            var resolved = viewModel ?? (IViewModel)serviceProvider.GetRequiredService(viewModelType);
            var view = new FakeView(resolved);
            Recorder.Views.Add(view);
            return view;
        }

        protected override Task MonitorViewLoadAsync(IView view, int timeoutMs = 500) => Recorder.LoadGate;

        protected override void DispatchOnUIThread(Action action) => action();

        public Task InitializeViewAsync(IView view) => InitializeViewAndViewModel(view, backNavigation: false);

        protected override void DetachFrameView(IView view)
        {
            if (view is FakeView fakeView)
            {
                fakeView.IsBound = false;
                fakeView.ViewModel = null!;
            }
        }
    }

    #endregion
}
