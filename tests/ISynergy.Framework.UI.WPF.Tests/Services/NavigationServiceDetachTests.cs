using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.UI.WPF.Controls.Validators;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using System.Windows.Controls;

namespace ISynergy.Framework.UI.WPF.Services;

// A view that leaves the shell frame must stop writing into its view model before the view model's scope is disposed.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class NavigationServiceDetachTests
{
    private sealed class ProbeView : ContentControl, IView
    {
        public IViewModel ViewModel { get; set; } = null!;

        public void Dispose()
        {
        }
    }

    private sealed class TestNavigationService()
        : NavigationService(
            Mock.Of<IExceptionHandlerService>(),
            Mock.Of<ICommonServices>(),
            Mock.Of<ILocalSettings>(),
            Mock.Of<IServiceScopeFactory>(),
            Mock.Of<ILogger<NavigationService>>())
    {
        public void Detach(IView view) => DetachFrameView(view);
    }

    [TestMethod]
    public void DetachFrameView_FrameworkElementView_ClearsTheDataContext() => StaTestRunner.Run(() =>
    {
        var view = new ProbeView { DataContext = new object() };

        new TestNavigationService().Detach(view);

        Assert.IsNull(view.DataContext);
    });

    [TestMethod]
    public void DetachFrameView_ViewThatIsNotAFrameworkElement_LeavesTheViewUntouched()
    {
        var view = new Mock<IView>();

        new TestNavigationService().Detach(view.Object);

        view.VerifyNoOtherCalls();
    }
}
