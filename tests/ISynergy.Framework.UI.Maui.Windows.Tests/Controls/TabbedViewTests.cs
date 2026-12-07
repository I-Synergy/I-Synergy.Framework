using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.UI.Maui.Controls;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class TabbedViewTests
{
    private sealed partial class TestTabbedView : ISynergy.Framework.UI.Controls.TabbedView
    {
        public TestTabbedView(IViewModel viewModel) : base(viewModel) { }

        public TestTabbedView(Type viewModelType) : base(viewModelType) { }
    }

    private static Mock<IViewModel> CreateViewModel(string title = "Tabs")
    {
        var viewModel = new Mock<IViewModel>();
        viewModel.SetupProperty(x => x.Title, title);
        return viewModel;
    }

    [TestMethod]
    public void Constructor_WithViewModel_BindsTheViewModelAndItsTitle() => WinUiTestHost.Run(() =>
    {
        var viewModel = CreateViewModel("Overview");

        var view = new TestTabbedView(viewModel.Object);

        Assert.AreSame(viewModel.Object, view.ViewModel);
        Assert.AreEqual("Overview", view.Title);
    });

    [TestMethod]
    public void Constructor_WithNullViewModel_ThrowsArgumentNullException() => WinUiTestHost.Run(() =>
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new TestTabbedView((IViewModel)null!));
    });

    [TestMethod]
    public void Constructor_WithNullViewModelType_ThrowsArgumentNullException() => WinUiTestHost.Run(() =>
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new TestTabbedView((Type)null!));
    });

    [TestMethod]
    public void Constructor_WithViewModelType_ResolvesTheViewModelFromAScopeOfTheApplication() => WinUiTestHost.Run(() =>
    {
        var viewModel = CreateViewModel("Resolved");
        var services = new ServiceCollection();
        services.AddScoped(_ => viewModel.Object);
        using var provider = services.BuildServiceProvider();
        using var application = new PlatformApplicationScope(provider);

        var view = new TestTabbedView(typeof(IViewModel));

        Assert.AreSame(viewModel.Object, view.ViewModel);
        view.Dispose();
    });

    [TestMethod]
    public void Dispose_ViewModelResolvedFromAScope_DisposesTheScope() => WinUiTestHost.Run(() =>
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => new DisposableProbe());
        services.AddScoped<IViewModel>(sp => { _ = sp.GetRequiredService<DisposableProbe>(); return CreateViewModel().Object; });
        using var provider = services.BuildServiceProvider();
        using var application = new PlatformApplicationScope(provider);
        var view = new TestTabbedView(typeof(IViewModel));
        var probe = DisposableProbe.Last!;

        view.Dispose();

        Assert.IsTrue(probe.IsDisposed);
    });

    private sealed partial class DisposableProbe : IDisposable
    {
        public DisposableProbe() => Last = this;

        public static DisposableProbe? Last { get; private set; }

        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
