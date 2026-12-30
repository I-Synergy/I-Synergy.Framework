using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.UI.Resources.Styles;
using ISynergy.Framework.UI.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.UI.Maui.Controls;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class SelectionWindowTests
{
    // Writing the initial selection back briefly clears it in the view model, which disables the Select button before
    // the window is shown. The button then keeps its disabled colors.
    [TestMethod]
    public void MultipleSelectionWindow_OpenedWithASelection_ShowsItWithoutWritingItBack() => WinUiTestHost.Run(() =>
    {
        using var application = new TestMauiApplication(new ContentPage()) { Resources = new Generic() };
        var viewModel = new Mock<IViewModel>();
        var selection = viewModel.As<IMultipleSelectionViewModel>();
        selection.SetupGet(x => x.SelectedItem).Returns(["A", "B"]);
        var window = new MultipleSelectionWindow();
        var list = ((IVisualTreeElement)window).GetVisualTreeDescendants().OfType<CollectionView>().Single();

        window.ViewModel = viewModel.Object;

        CollectionAssert.AreEqual(new object[] { "A", "B" }, list.SelectedItems.ToArray());
        selection.Verify(x => x.SetSelectedItem(It.IsAny<IEnumerable<object>>()), Times.Never);

        list.SelectedItems.Add("C");

        selection.Verify(x => x.SetSelectedItem(It.IsAny<IEnumerable<object>>()), Times.Once);
    });

    [TestMethod]
    [DataRow(false, AppTheme.Light, "#D6E4FF")]
    [DataRow(false, AppTheme.Dark, "#33415C")]
    [DataRow(true, AppTheme.Light, "#D6E4FF")]
    [DataRow(true, AppTheme.Dark, "#33415C")]
    public void ItemTemplate_Selected_ColorsTheItemUntilItIsDeselected(bool isMultiple, AppTheme theme, string expected) => WinUiTestHost.Run(() =>
    {
        using var application = new TestMauiApplication(new ContentPage()) { Resources = new Generic(), UserAppTheme = theme };
        ISynergy.Framework.UI.Controls.Window window = isMultiple ? new MultipleSelectionWindow() : new SingleSelectionWindow();
        var list = ((IVisualTreeElement)window).GetVisualTreeDescendants().OfType<CollectionView>().Single();
        var item = (View)list.ItemTemplate.CreateContent();

        VisualStateManager.GoToState(item, "Selected");

        Assert.AreEqual(Color.FromArgb(expected), item.BackgroundColor);
        Assert.IsTrue(Brush.IsNullOrEmpty(item.Background), "A background brush would cover the background color.");

        VisualStateManager.GoToState(item, "Normal");

        Assert.AreEqual(Colors.Transparent, item.BackgroundColor);
    });
}
