using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Commands;
using ISynergy.Framework.UI.Resources.Styles;
using Microsoft.Maui;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.ComponentModel;
using System.Windows.Input;
using MauiWindow = ISynergy.Framework.UI.Controls.Window;

namespace ISynergy.Framework.UI.Maui.Controls;

// DialogService creates the window, and with it the applied template, before it assigns the view model. The templates
// therefore have to pick up a view model that arrives later.
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class DialogTemplateTests
{
    private const string InitialTitle = "Edit customer";

    private static readonly object s_selectedItem = new();

    private static (MauiWindow Window, ContentView Host) CreateWindow(string templateKey)
    {
        var host = new ContentView { ControlTemplate = (ControlTemplate)new Generic()[templateKey] };
        return (new MauiWindow { Content = host }, host);
    }

    private static List<T> FindAll<T>(ContentView host) =>
        ((IVisualTreeElement)host).GetVisualTreeDescendants().OfType<T>().ToList();

    private static void SetupViewModel<TViewModel>(Mock<TViewModel> viewModel, Action cancelled)
        where TViewModel : class, IViewModel
    {
        viewModel.SetupProperty(x => x.Title, InitialTitle);
        viewModel.SetupGet(x => x.CancelCommand).Returns(new AsyncRelayCommand(() =>
        {
            cancelled();
            return Task.CompletedTask;
        }));
    }

    private static Mock<ICommand> CreateCommand()
    {
        var command = new Mock<ICommand>();
        command.Setup(x => x.CanExecute(It.IsAny<object?>())).Returns(true);
        return command;
    }

    private static void AssertTitleAndButtonsWork<TViewModel>(string templateKey, Mock<TViewModel> viewModel, Mock<ICommand> confirmCommand)
        where TViewModel : class, IViewModel
    {
        var cancelled = 0;
        SetupViewModel(viewModel, () => cancelled++);
        var (window, host) = CreateWindow(templateKey);
        var title = FindAll<Label>(host)[0];
        var buttons = FindAll<Button>(host);
        Assert.HasCount(2, buttons);

        window.ViewModel = viewModel.Object;

        Assert.AreEqual(InitialTitle, title.Text);

        ((IButtonController)buttons[0]).SendClicked();
        confirmCommand.Verify(x => x.Execute(s_selectedItem), Times.Once);
        Assert.AreEqual(0, cancelled);

        ((IButtonController)buttons[1]).SendClicked();
        Assert.AreEqual(1, cancelled);

        viewModel.Object.Title = "Renamed";
        viewModel.Raise(x => x.PropertyChanged += null, new PropertyChangedEventArgs(nameof(IViewModel.Title)));
        Assert.AreEqual("Renamed", title.Text);
    }

    [TestMethod]
    public void DefaultDialogTemplate_ViewModelSetAfterCreation_ShowsTheTitleAndRunsBothButtons() => WinUiTestHost.Run(() =>
    {
        var submit = CreateCommand();
        var viewModel = new Mock<IDialogViewModel>();
        viewModel.SetupGet(x => x.SelectedItem).Returns(s_selectedItem);
        viewModel.SetupGet(x => x.SubmitCommand).Returns(submit.Object);

        AssertTitleAndButtonsWork("DefaultDialogTemplate", viewModel, submit);
    });

    [TestMethod]
    [DataRow("DefaultSingleSelectionDialogTemplate")]
    [DataRow("DefaultSelectionDialogTemplate")]
    public void SelectionDialogTemplate_ViewModelSetAfterCreation_ShowsTheTitleAndRunsBothButtons(string templateKey) => WinUiTestHost.Run(() =>
    {
        var select = CreateCommand();
        var viewModel = new Mock<ISelectionViewModel>();
        viewModel.SetupGet(x => x.SelectedItem).Returns(s_selectedItem);
        viewModel.SetupGet(x => x.SelectCommand).Returns(select.Object);

        AssertTitleAndButtonsWork(templateKey, viewModel, select);
    });

    // Also covers DefaultCleanDialogTemplate, which has no title or buttons of its own.
    [TestMethod]
    [DataRow("DefaultDialogTemplate")]
    [DataRow("DefaultSingleSelectionDialogTemplate")]
    [DataRow("DefaultSelectionDialogTemplate")]
    [DataRow("DefaultCleanDialogTemplate")]
    public void DialogTemplate_ViewModelSetAfterCreationAndClosed_FollowsAndReleasesTheViewModel(string templateKey) => WinUiTestHost.Run(() =>
    {
        var viewModel = new Mock<IViewModel>();
        var (window, host) = CreateWindow(templateKey);
        var root = FindAll<Border>(host)[0];
        window.ViewModel = viewModel.Object;
        Assert.AreSame(viewModel.Object, root.BindingContext);

        viewModel.Raise(x => x.Closed += null, EventArgs.Empty);

        Assert.IsNull(root.BindingContext);
    });

    [TestMethod]
    [DataRow("DefaultDialogTemplate")]
    [DataRow("DefaultSingleSelectionDialogTemplate")]
    [DataRow("DefaultSelectionDialogTemplate")]
    [DataRow("DefaultCleanDialogTemplate")]
    public void DialogTemplate_LightTheme_ShowsTheLightestTintOnADimmedPage(string templateKey) => WinUiTestHost.Run(() =>
    {
        using var application = new TestMauiApplication(new ContentPage()) { UserAppTheme = AppTheme.Light };
        var tinted = Color.FromArgb("#F5F5F5");
        var (window, host) = CreateWindow(templateKey);
        window.Resources = new Generic { ["TintedGray000"] = tinted };

        Assert.AreEqual(tinted, ((SolidColorBrush)FindAll<Border>(host)[0].Background).Color);
        Assert.AreEqual(0.2f, ((SolidColorBrush)window.Background).Color.Alpha, 0.01f);
    });

    [TestMethod]
    public void DialogTemplate_DarkTheme_KeepsTheTintedDialogOnATransparentPage() => WinUiTestHost.Run(() =>
    {
        using var application = new TestMauiApplication(new ContentPage()) { UserAppTheme = AppTheme.Dark };
        var tinted = Color.FromArgb("#212121");
        var (window, host) = CreateWindow("DefaultDialogTemplate");
        window.Resources = new Generic { ["TintedGray900"] = tinted };

        Assert.AreEqual(tinted, ((SolidColorBrush)FindAll<Border>(host)[0].Background).Color);
        Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)window.Background).Color);
    });
}
