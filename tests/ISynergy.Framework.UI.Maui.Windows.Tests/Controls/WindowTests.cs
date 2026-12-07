using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using MauiWindow = ISynergy.Framework.UI.Controls.Window;

namespace ISynergy.Framework.UI.Maui.Controls;

// The dialog window is the page that hosts a dialog view model; it follows the view model's title and releases it on close.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class WindowTests
{
    private static Mock<IViewModel> CreateViewModel(string title = "Dialog")
    {
        var viewModel = new Mock<IViewModel>();
        viewModel.SetupProperty(x => x.Title, title);
        return viewModel;
    }

    [TestMethod]
    public void ViewModel_Set_BecomesTheBindingContextAndTheGetterReturnsIt() => WinUiTestHost.Run(() =>
    {
        var viewModel = CreateViewModel();
        var window = new MauiWindow();

        window.ViewModel = viewModel.Object;

        Assert.AreSame(viewModel.Object, window.BindingContext);
        Assert.AreSame(viewModel.Object, window.ViewModel);
    });

    [TestMethod]
    public void ViewModel_Set_PageTitleFollowsTheViewModelTitle() => WinUiTestHost.Run(() =>
    {
        var viewModel = CreateViewModel("Edit customer");
        var window = new MauiWindow();

        window.ViewModel = viewModel.Object;

        Assert.AreEqual("Edit customer", window.Title);
    });

    [TestMethod]
    public void ViewModel_NoBindingContext_GetterReturnsNull() => WinUiTestHost.Run(() =>
    {
        var window = new MauiWindow();

        Assert.IsNull(window.ViewModel);
    });

    [TestMethod]
    public void ViewModelClosed_Raised_ReleasesTheBindingContext() => WinUiTestHost.Run(() =>
    {
        var viewModel = CreateViewModel();
        var window = new MauiWindow { ViewModel = viewModel.Object };

        viewModel.Raise(x => x.Closed += null, EventArgs.Empty);

        Assert.IsNull(window.BindingContext);
    });

    [TestMethod]
    public void ViewModel_ReplacedByAnother_IgnoresTheClosedEventOfTheOldOne() => WinUiTestHost.Run(() =>
    {
        var oldViewModel = CreateViewModel();
        var newViewModel = CreateViewModel();
        var window = new MauiWindow { ViewModel = oldViewModel.Object };

        window.ViewModel = newViewModel.Object;
        oldViewModel.Raise(x => x.Closed += null, EventArgs.Empty);

        Assert.AreSame(newViewModel.Object, window.BindingContext);
    });

    [TestMethod]
    public void SendBackButtonPressed_ViewModelNotDisposed_ClosesTheViewModelAndHandlesTheButton() => WinUiTestHost.Run(() =>
    {
        var viewModel = CreateViewModel();
        viewModel.SetupGet(x => x.IsDisposed).Returns(false);
        var window = new MauiWindow { ViewModel = viewModel.Object };

        var handled = window.SendBackButtonPressed();

        Assert.IsTrue(handled);
        viewModel.Verify(x => x.CloseAsync(), Times.Once);
    });

    [TestMethod]
    public void SendBackButtonPressed_ViewModelDisposed_DoesNotCloseTheViewModel() => WinUiTestHost.Run(() =>
    {
        var viewModel = CreateViewModel();
        viewModel.SetupGet(x => x.IsDisposed).Returns(true);
        var window = new MauiWindow { ViewModel = viewModel.Object };

        window.SendBackButtonPressed();

        viewModel.Verify(x => x.CloseAsync(), Times.Never);
    });

    [TestMethod]
    public void Dispose_WithViewModel_ReleasesTheBindingContext() => WinUiTestHost.Run(() =>
    {
        var window = new MauiWindow { ViewModel = CreateViewModel().Object };

        window.Dispose();

        Assert.IsNull(window.BindingContext);
    });

    [TestMethod]
    public void CloseAsync_Called_ThrowsNotSupported() => WinUiTestHost.Run(() =>
    {
        var window = new MauiWindow();

        Assert.ThrowsExactly<NotSupportedException>(() => window.CloseAsync());
    });
}
