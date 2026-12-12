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
[OSCondition(OperatingSystems.Windows)]
public partial class SplashScreenViewModelTests
{
    private sealed partial class ExtendedSplashScreenViewModel : SplashScreenViewModel
    {
        public ExtendedSplashScreenViewModel()
            : base(Mock.Of<ICommonServices>(), NullLogger<SplashScreenViewModel>.Instance)
        {
            ExtraCommand = new AsyncRelayCommand(() => Task.CompletedTask);
        }

        public AsyncRelayCommand ExtraCommand { get; }

        public override IEnumerable<ICommand> GetCommands() => base.GetCommands().Append(ExtraCommand);
    }

    private sealed partial class CancellableCommand(bool isCancellationSupported) : ICommand, ICancellationAwareCommand
    {
        public int CancelCalls { get; private set; }

        public bool IsCancellationSupported { get; } = isCancellationSupported;

        public void Cancel() => CancelCalls++;

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed partial class CancellableSplashScreenViewModel(params ICommand[] commands) : SplashScreenViewModel(Mock.Of<ICommonServices>(), NullLogger<SplashScreenViewModel>.Instance)
    {
        public override IEnumerable<ICommand> GetCommands() => base.GetCommands().Concat(commands);
    }

    private static SplashScreenViewModel Create() =>
        new(Mock.Of<ICommonServices>(), NullLogger<SplashScreenViewModel>.Instance);

    [TestMethod]
    public void GetCommands_ReturnsCloseAndCancel()
    {
        var viewModel = Create();

        var commands = viewModel.GetCommands().ToList();

        Assert.AreSequenceEqual(new ICommand[] { viewModel.CloseCommand, viewModel.CancelCommand }, commands);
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

        Assert.AreSequenceEqual(new object[] { viewModel.CloseCommand, viewModel.CancelCommand }, raised, SequenceOrder.InAnyOrder);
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
        var viewModel = Create();
        var raised = new List<object?>();
        viewModel.CloseCommand.CanExecuteChanged += (s, _) => raised.Add(s);
        viewModel.CancelCommand.CanExecuteChanged += (s, _) => raised.Add(s);

        viewModel.OnNavigatedFrom();

        Assert.IsEmpty(raised);
    }

    [TestMethod]
    public void OnNavigatedFrom_CommandSupportsCancellation_CancelsIt()
    {
        var command = new CancellableCommand(isCancellationSupported: true);
        var viewModel = new CancellableSplashScreenViewModel(command);

        viewModel.OnNavigatedFrom();

        Assert.AreEqual(1, command.CancelCalls);
    }

    [TestMethod]
    public void OnNavigatedFrom_CommandDoesNotSupportCancellation_DoesNotCancelIt()
    {
        var command = new CancellableCommand(isCancellationSupported: false);
        var viewModel = new CancellableSplashScreenViewModel(command);

        viewModel.OnNavigatedFrom();

        Assert.AreEqual(0, command.CancelCalls);
    }
}
