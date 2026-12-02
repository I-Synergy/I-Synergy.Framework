using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Commands;
using ISynergy.Framework.Mvvm.Commands;
using ISynergy.Framework.UI.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Windows.Input;

namespace ISynergy.Framework.UI.ViewModels;

[TestClass]
public class SplashScreenViewModelTests
{
    private sealed class ExtendedSplashScreenViewModel : SplashScreenViewModel
    {
        public ExtendedSplashScreenViewModel()
            : base(Mock.Of<ICommonServices>(), NullLogger<SplashScreenViewModel>.Instance)
        {
            ExtraCommand = new AsyncRelayCommand(() => Task.CompletedTask);
        }

        public AsyncRelayCommand ExtraCommand { get; }

        public override IEnumerable<ICommand> GetCommands() => base.GetCommands().Append(ExtraCommand);
    }

    private static SplashScreenViewModel Create() =>
        new(Mock.Of<ICommonServices>(), NullLogger<SplashScreenViewModel>.Instance);

    [TestMethod]
    public void GetCommands_ReturnsCloseAndCancel()
    {
        var viewModel = Create();

        var commands = viewModel.GetCommands().ToList();

        CollectionAssert.AreEqual(new ICommand[] { viewModel.CloseCommand, viewModel.CancelCommand }, commands);
    }

    [TestMethod]
    public void ViewModel_IsACommandProvider()
    {
        Assert.IsInstanceOfType<ICommandProvider>(Create());
    }

    [TestMethod]
    public void OnNavigatedTo_ResetsEveryCommandState()
    {
        var viewModel = Create();
        var raised = new List<object?>();
        viewModel.CloseCommand.CanExecuteChanged += (s, _) => raised.Add(s);
        viewModel.CancelCommand.CanExecuteChanged += (s, _) => raised.Add(s);

        viewModel.OnNavigatedTo();

        CollectionAssert.AreEquivalent(new object[] { viewModel.CloseCommand, viewModel.CancelCommand }, raised);
    }

    [TestMethod]
    public void OnNavigatedTo_ReachesCommandsAddedByAnOverride()
    {
        var viewModel = new ExtendedSplashScreenViewModel();
        var raised = 0;
        viewModel.ExtraCommand.CanExecuteChanged += (_, _) => raised++;

        viewModel.OnNavigatedTo();

        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void OnNavigatedFrom_WithoutCancellableCommands_DoesNotThrow()
    {
        Create().OnNavigatedFrom();
    }
}
