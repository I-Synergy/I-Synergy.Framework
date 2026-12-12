using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Enumerations;
using ISynergy.Framework.Mvvm.Extensions;
using ISynergy.Framework.UI.Services;
using ISynergy.Framework.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using MvvmIView = ISynergy.Framework.Mvvm.Abstractions.IView;

namespace ISynergy.Framework.UI.Maui.Services;

// The MAUI blade service adds the blade to a pane host on tablet and desktop and pushes a modal page otherwise. The
// view types, the owner and the blade view model are test doubles; the service itself is the real one.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class BladeServiceTests
{
    public TestContext TestContext { get; set; } = null!;

    public sealed class Entity;

    private sealed partial class BladeProbePage : ContentPage, MvvmIView
    {
        public IViewModel ViewModel { get; set; } = null!;

        public void Dispose()
        {
        }
    }

    private sealed partial class BladeProbeView : MvvmIView
    {
        public IViewModel ViewModel { get; set; } = null!;

        public bool IsEnabled { get; set; }

        public void Dispose()
        {
        }
    }

    private sealed class RecordingLogger : ILogger<BladeService>
    {
        private readonly List<(LogLevel Level, string Message)> _entries = [];

        public IReadOnlyList<(LogLevel Level, string Message)> Entries => _entries;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            _entries.Add((logLevel, formatter(state, exception)));
    }

    private sealed class TestBladeService(IServiceScopeFactory scopeFactory, IExceptionHandlerService exceptionHandler, ILogger<BladeService> logger, Type? viewType)
        : BladeService(scopeFactory, exceptionHandler, logger)
    {
        public Type? ViewTypeOverride { get; set; } = viewType;

        protected override Type? ResolveViewType(IViewModel bladeVm) => ViewTypeOverride;

        public Type? ResolveViewTypeUsingBase(IViewModel bladeVm) => base.ResolveViewType(bladeVm);

        /// <summary>Completes the load wait at once, so the whole open runs on the calling (UI) thread.</summary>
        public bool SkipLoadWait { get; set; }

        protected override Task MonitorViewLoadAsync(MvvmIView view, int timeoutMs = 500) =>
            SkipLoadWait ? Task.CompletedTask : base.MonitorViewLoadAsync(view, timeoutMs);

        public Task Open(IViewModelBladeView owner, IViewModelBlade bladeVm, IServiceProvider serviceProvider) =>
            SetupAndOpenBladeAsync(owner, bladeVm, serviceProvider);

        public Task Monitor(MvvmIView view, int timeoutMs) => base.MonitorViewLoadAsync(view, timeoutMs);

        public IViewModelBladeView Host(IViewModelBladeView owner, BladeHostTargets target) => ResolveBladeHost(owner, target);
    }

    private RecordingLogger _logger = null!;
    private Mock<IViewModelBladeView> _owner = null!;
    private Mock<IViewModelBlade<Entity>> _blade = null!;
    private ServiceCollection _services = null!;

    [TestInitialize]
    public void Setup()
    {
        _logger = new RecordingLogger();

        _owner = new Mock<IViewModelBladeView>();
        _owner.SetupProperty(x => x.Blades, []);
        _owner.SetupProperty(x => x.IsPaneVisible);

        _blade = new Mock<IViewModelBlade<Entity>>();
        _blade.SetupProperty(x => x.Owner!);
        _blade.SetupProperty(x => x.IsInitialized);

        _services = new ServiceCollection();
        _services.AddTransient<BladeProbePage>();
        _services.AddTransient<BladeProbeView>();
    }

    private TestBladeService CreateService(Type? viewType) =>
        new(Mock.Of<IServiceScopeFactory>(), Mock.Of<IExceptionHandlerService>(), _logger, viewType);

    private static BladeProbePage CreatePage()
    {
        BladeProbePage? page = null;
        WinUiTestHost.Run(() => page = new BladeProbePage());
        return page!;
    }

    [TestMethod]
    public void ResolveViewType_SingleSelectionViewModel_ReturnsTheSingleSelectionView()
    {
        var service = CreateService(null);
        var viewModel = new Mock<IViewModel>();
        viewModel.As<ISingleSelectionViewModel>();

        Assert.AreEqual(typeof(SingleSelectionView), service.ResolveViewTypeUsingBase(viewModel.Object));
    }

    [TestMethod]
    public void ResolveViewType_MultipleSelectionViewModel_ReturnsTheMultipleSelectionView()
    {
        var service = CreateService(null);
        var viewModel = new Mock<IViewModel>();
        viewModel.As<IMultipleSelectionViewModel>();

        Assert.AreEqual(typeof(MultipleSelectionView), service.ResolveViewTypeUsingBase(viewModel.Object));
    }

    [TestMethod]
    public async Task SetupAndOpenBladeAsync_ViewTypeCannotBeResolved_ThrowsInvalidOperationException()
    {
        var service = CreateService(null);
        using var provider = _services.BuildServiceProvider();

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.Open(_owner.Object, _blade.Object, provider));
    }

    [TestMethod]
    public async Task SetupAndOpenBladeAsync_ViewIsNotAPage_ShowsTheBladeInTheOwnerAndWarns()
    {
        var service = CreateService(typeof(BladeProbeView));
        using var provider = _services.BuildServiceProvider();

        await OnUiThreadAsync(() => service.Open(_owner.Object, _blade.Object, provider));

        Assert.HasCount(1, _owner.Object.Blades!);
        Assert.IsInstanceOfType<BladeProbeView>(_owner.Object.Blades![0]);
        Assert.AreSame(_blade.Object, _owner.Object.Blades[0].ViewModel);
        Assert.IsTrue(_owner.Object.IsPaneVisible);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains("not a Page", StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task SetupAndOpenBladeAsync_OpenBlade_InitializesAndNotifiesTheBladeOnce()
    {
        var service = CreateService(typeof(BladeProbeView));
        using var provider = _services.BuildServiceProvider();

        await service.Open(_owner.Object, _blade.Object, provider);

        _blade.Verify(x => x.InitializeAsync(), Times.Once);
        _blade.Verify(x => x.OnNavigatedTo(), Times.Once);
        Assert.AreSame(_owner.Object, _blade.Object.Owner);
    }

    [TestMethod]
    public async Task SetupAndOpenBladeAsync_BladeAlreadyInitialized_DoesNotInitializeAgain()
    {
        _blade.Object.IsInitialized = true;
        var service = CreateService(typeof(BladeProbeView));
        using var provider = _services.BuildServiceProvider();

        await service.Open(_owner.Object, _blade.Object, provider);

        _blade.Verify(x => x.InitializeAsync(), Times.Never);
        Assert.HasCount(1, _owner.Object.Blades!);
    }

    [TestMethod]
    public async Task SetupAndOpenBladeAsync_BladeDisposedBeforeItLoads_IsNeitherInitializedNorShown()
    {
        _blade.SetupGet(x => x.IsDisposed).Returns(true);
        var service = CreateService(typeof(BladeProbeView));
        using var provider = _services.BuildServiceProvider();

        await service.Open(_owner.Object, _blade.Object, provider);

        _blade.Verify(x => x.InitializeAsync(), Times.Never);
        Assert.IsEmpty(_owner.Object.Blades!);
    }

    [TestMethod]
    public async Task SetupAndOpenBladeAsync_BladeDisposedWhileInitializing_IsNotNotifiedOrShown()
    {
        _blade.Setup(x => x.InitializeAsync())
            .Callback(() => _blade.SetupGet(x => x.IsDisposed).Returns(true))
            .Returns(Task.CompletedTask);
        var service = CreateService(typeof(BladeProbeView));
        using var provider = _services.BuildServiceProvider();

        await service.Open(_owner.Object, _blade.Object, provider);

        _blade.Verify(x => x.OnNavigatedTo(), Times.Never);
        Assert.IsEmpty(_owner.Object.Blades!);
    }

    [TestMethod]
    public async Task SetupAndOpenBladeAsync_PageWithoutAWindowRoot_FallsBackToTheOverlayPane()
    {
        // Application.Current is null in the headless host, so there is no root page to push a modal onto.
        var service = CreateService(typeof(BladeProbePage));
        using var provider = _services.BuildServiceProvider();

        await OnUiThreadAsync(() => service.Open(_owner.Object, _blade.Object, provider));

        Assert.HasCount(1, _owner.Object.Blades!);
        Assert.IsInstanceOfType<BladeProbePage>(_owner.Object.Blades![0]);
        Assert.IsTrue(_owner.Object.IsPaneVisible);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains("No root page", StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task SetupAndOpenBladeAsync_PaneHostAttachedOnDesktop_ShowsTheBladeInThePaneWithoutWarning()
    {
        var registry = new BladeViewHostRegistry();
        var host = new object();
        registry.Register(host);
        _services.AddSingleton<IBladeViewHost>(registry);
        using var provider = _services.BuildServiceProvider();
        using var application = new PlatformApplicationScope(provider);
        var service = CreateService(typeof(BladeProbePage));

        await OnUiThreadAsync(() => service.Open(_owner.Object, _blade.Object, provider));

        GC.KeepAlive(host);
        Assert.HasCount(1, _owner.Object.Blades!);
        Assert.DoesNotContain(e => e.Level >= LogLevel.Warning, _logger.Entries);
    }

    [TestMethod]
    public void ResolveBladeHost_OwnerTarget_ReturnsTheOwner()
    {
        var service = CreateService(null);

        Assert.AreSame(_owner.Object, service.Host(_owner.Object, BladeHostTargets.Owner));
    }

    [TestMethod]
    public void ResolveBladeHost_ShellTargetWithoutRegisteredHost_ReturnsTheOwner()
    {
        using var provider = _services.BuildServiceProvider();
        using var application = new PlatformApplicationScope(provider);
        var service = CreateService(null);

        Assert.AreSame(_owner.Object, service.Host(_owner.Object, BladeHostTargets.Shell));
    }

    [TestMethod]
    public void ResolveBladeHost_ShellTargetWithRegisteredHost_ReturnsTheShellHost()
    {
        var commonServices = new Mock<ICommonServices>();
        commonServices.SetupGet(s => s.MessengerService).Returns(Mock.Of<IMessengerService>());
        using var shellHost = new BladeHostViewModel(commonServices.Object, NullLogger<BladeHostViewModel>.Instance);
        _services.AddSingleton(shellHost);
        using var provider = _services.BuildServiceProvider();
        using var application = new PlatformApplicationScope(provider);
        var service = CreateService(null);

        Assert.AreSame(shellHost, service.Host(_owner.Object, BladeHostTargets.Shell));
    }

    [TestMethod]
    public void RemoveBlade_PageBlade_ClearsThePageBindingContextBeforeItIsRemoved()
    {
        var page = CreatePage();
        var bladeViewModel = new Mock<IViewModelBlade>();
        bladeViewModel.SetupProperty(x => x.Owner!, _owner.Object);
        page.ViewModel = bladeViewModel.Object;
        WinUiTestHost.Run(() => page.BindingContext = bladeViewModel.Object);
        _owner.Object.Blades!.Add(page);
        var service = CreateService(null);

        service.RemoveBlade(_owner.Object, bladeViewModel.Object);

        Assert.IsNull(page.BindingContext);
        Assert.IsEmpty(_owner.Object.Blades);
    }

    [TestMethod]
    public async Task MonitorViewLoadAsync_ViewIsNotAnElement_ReturnsImmediately()
    {
        var service = CreateService(null);

        var monitoring = service.Monitor(new BladeProbeView(), 5_000);

        await monitoring.WaitAsync(TimeSpan.FromSeconds(2), TestContext.CancellationToken);

        Assert.IsTrue(monitoring.IsCompletedSuccessfully);
    }

    [TestMethod]
    public async Task MonitorViewLoadAsync_ElementThatNeverLoads_ReturnsAfterTheTimeout()
    {
        var service = CreateService(null);
        var page = CreatePage();

        var monitoring = service.Monitor(page, 50);

        await monitoring.WaitAsync(TimeSpan.FromSeconds(5), TestContext.CancellationToken);

        Assert.IsTrue(monitoring.IsCompletedSuccessfully);
    }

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

    private static async Task OnUiThreadAsync(Func<Task> start)
    {
        Task? started = null;
        WinUiTestHost.Run(() => started = start());
        await started!;
    }

    private static T OnUiThread<T>(Func<T> read)
    {
        T result = default!;
        WinUiTestHost.Run(() => result = read());
        return result;
    }

    [TestMethod]
    public async Task SetupAndOpenBladeAsync_PageWithAWindowRoot_PushesTheBladeAsAModalPage()
    {
        using var application = CreateApplication(out var root);
        var service = CreateService(typeof(BladeProbePage));
        service.SkipLoadWait = true;
        using var provider = _services.BuildServiceProvider();

        await OnUiThreadAsync(() => service.Open(_owner.Object, _blade.Object, provider));

        var modal = OnUiThread(() => root.Navigation.ModalStack.SingleOrDefault());
        Assert.IsInstanceOfType<BladeProbePage>(modal);
        Assert.IsEmpty(_owner.Object.Blades!);
    }

    [TestMethod]
    public async Task OpenBladeAsync_PageBladeClosed_PopsTheModalPageAndDisposesTheBladeScope()
    {
        using var application = CreateApplication(out var root);
        var scopeProbe = new ScopeProbe();
        _services.AddScoped(_ => scopeProbe);
        _services.AddScoped<IViewModelBlade<Entity>>(sp =>
        {
            _ = sp.GetRequiredService<ScopeProbe>();
            return _blade.Object;
        });
        using var provider = _services.BuildServiceProvider();
        var service = new TestBladeService(provider.GetRequiredService<IServiceScopeFactory>(), Mock.Of<IExceptionHandlerService>(), _logger, typeof(BladeProbePage)) { SkipLoadWait = true };

        await OnUiThreadAsync(() => service.OpenBladeAsync<IViewModelBlade<Entity>, Entity>(_owner.Object));
        Assert.HasCount(1, OnUiThread(() => root.Navigation.ModalStack));

        WinUiTestHost.Run(() => _blade.Raise(x => x.Closed += null, EventArgs.Empty));
        await WaitUntilAsync(() => OnUiThread(() => root.Navigation.ModalStack.Count) == 0);

        Assert.IsTrue(scopeProbe.IsDisposed);
    }

    [TestMethod]
    public async Task OpenBladeAsync_BladeClosedWhileItIsBeingShown_PopsTheModalPageAgain()
    {
        using var application = CreateApplication(out var root);
        _blade.Setup(x => x.OnNavigatedTo()).Callback(() => _blade.Raise(b => b.Closed += null, EventArgs.Empty));
        _services.AddScoped<IViewModelBlade<Entity>>(_ => _blade.Object);
        using var provider = _services.BuildServiceProvider();
        var service = new TestBladeService(provider.GetRequiredService<IServiceScopeFactory>(), Mock.Of<IExceptionHandlerService>(), _logger, typeof(BladeProbePage)) { SkipLoadWait = true };

        await OnUiThreadAsync(() => service.OpenBladeAsync<IViewModelBlade<Entity>, Entity>(_owner.Object));

        await WaitUntilAsync(() => OnUiThread(() => root.Navigation.ModalStack.Count) == 0);
        Assert.IsEmpty(OnUiThread(() => root.Navigation.ModalStack));
    }

    [TestMethod]
    public async Task SetupAndOpenBladeAsync_ModalPageCannotBePushed_FallsBackToTheOverlayPaneAndLogsTheError()
    {
        // A page that already has a parent cannot be pushed as a modal.
        using var application = CreateApplication(out _);
        var page = OnUiThread(() => new BladeProbePage());
        WinUiTestHost.Run(() => page.Parent = new ContentPage());
        _services.AddSingleton(page);
        var service = CreateService(typeof(BladeProbePage));
        service.SkipLoadWait = true;
        using var provider = _services.BuildServiceProvider();

        await OnUiThreadAsync(() => service.Open(_owner.Object, _blade.Object, provider));

        Assert.HasCount(1, _owner.Object.Blades!);
        Assert.AreSame(page, _owner.Object.Blades![0]);
        Assert.Contains(e => e.Level == LogLevel.Error && e.Message.Contains("Failed to present blade", StringComparison.Ordinal), _logger.Entries);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);

        while (!condition() && DateTime.UtcNow < deadline)
            await Task.Delay(20);

        Assert.IsTrue(condition(), "The condition was not met within 5 seconds.");
    }

    private sealed partial class ScopeProbe : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
