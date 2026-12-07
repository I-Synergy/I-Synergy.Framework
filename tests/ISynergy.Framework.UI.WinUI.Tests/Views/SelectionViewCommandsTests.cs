using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Commands;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Windows.Input;

namespace ISynergy.Framework.UI;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class SelectionViewCommandsTests
{
    private static Mock<ICommand> Command(bool canExecute)
    {
        var command = new Mock<ICommand>();
        command.Setup(c => c.CanExecute(It.IsAny<object?>())).Returns(canExecute);
        return command;
    }

    [TestMethod]
    public void Refresh_RunsRefreshCommandWithTheQuery()
    {
        var command = Command(canExecute: true);
        var viewModel = new Mock<ISelectionViewModel>();
        viewModel.SetupGet(v => v.RefreshCommand).Returns(command.Object);

        SelectionViewCommands.Refresh(viewModel.Object, "abc");

        command.Verify(c => c.Execute("abc"), Times.Once);
    }

    [TestMethod]
    public void Refresh_DoesNothing_WhenCommandCannotExecute()
    {
        var command = Command(canExecute: false);
        var viewModel = new Mock<ISelectionViewModel>();
        viewModel.SetupGet(v => v.RefreshCommand).Returns(command.Object);

        SelectionViewCommands.Refresh(viewModel.Object, "abc");

        command.Verify(c => c.Execute(It.IsAny<object?>()), Times.Never);
    }

    [TestMethod]
    public void Refresh_IgnoresMissingViewModelOrCommand()
    {
        Exception? thrown = null;

        try
        {
            SelectionViewCommands.Refresh(null, "abc");
            SelectionViewCommands.Refresh(new object(), "abc");
            SelectionViewCommands.Refresh(Mock.Of<ISelectionViewModel>(), "abc");
        }
        catch (Exception ex)
        {
            thrown = ex;
        }

        Assert.IsNull(thrown);
    }

    [TestMethod]
    public void Select_RunsSelectCommandWithTheSelectedItem()
    {
        var item = new object();
        var command = Command(canExecute: true);
        var viewModel = new Mock<ISelectionViewModel>();
        viewModel.SetupGet(v => v.SelectCommand).Returns(command.Object);
        viewModel.SetupGet(v => v.SelectedItem).Returns(item);

        SelectionViewCommands.Select(viewModel.Object);

        command.Verify(c => c.CanExecute(item), Times.Once);
        command.Verify(c => c.Execute(item), Times.Once);
    }

    [TestMethod]
    public void Select_SingleSelectionOnlyViewModel_RunsItsCommand()
    {
        var item = new object();
        object? executed = null;
        var command = new AsyncRelayCommand<object>(parameter =>
        {
            executed = parameter;
            return Task.CompletedTask;
        });
        var viewModel = new Mock<ISingleSelectionViewModel>();
        viewModel.SetupGet(v => v.SelectCommand).Returns(command);
        viewModel.SetupGet(v => v.SelectedItem).Returns(item);

        SelectionViewCommands.Select(viewModel.Object);

        Assert.AreSame(item, executed);
    }

    [TestMethod]
    public void Select_MultipleSelectionOnlyViewModel_PassesTheList()
    {
        var items = new List<object> { 1, 2 };
        object? executed = null;
        var command = new AsyncRelayCommand<object>(parameter =>
        {
            executed = parameter;
            return Task.CompletedTask;
        });
        var viewModel = new Mock<IMultipleSelectionViewModel>();
        viewModel.SetupGet(v => v.SelectCommand).Returns(command);
        viewModel.SetupGet(v => v.SelectedItem).Returns(items);

        SelectionViewCommands.Select(viewModel.Object);

        Assert.AreSame(items, executed);
    }

    [TestMethod]
    public void Select_IgnoresUnknownViewModel()
    {
        Exception? thrown = null;

        try
        {
            SelectionViewCommands.Select(null);
            SelectionViewCommands.Select(new object());
        }
        catch (Exception ex)
        {
            thrown = ex;
        }

        Assert.IsNull(thrown);
    }
}
