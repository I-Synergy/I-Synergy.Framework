using ISynergy.Framework.Automations.Actions;
using ISynergy.Framework.Automations.Services.Executors;
using Moq;
using System.Windows.Input;

namespace ISynergy.Framework.Automations.Tests.Executors;

/// <summary>
/// Tests for <see cref="CommandActionExecutor"/>.
/// </summary>
[TestClass]
public class CommandActionExecutorTests
{
    [TestMethod]
    public async Task CreateTaskAsync_CanExecuteTurnsFalseBeforeRun_DoesNotExecuteCommand()
    {
        var command = new Mock<ICommand>();
        command.SetupSequence(c => c.CanExecute(It.IsAny<object?>())).Returns(true).Returns(false);
        var action = new CommandAction(Guid.NewGuid(), command.Object);

        var task = new CommandActionExecutor().CreateTaskAsync(action, null!, new CancellationTokenSource(), null!);
        Assert.IsNotNull(task);
        await task.Invoke();

        command.Verify(c => c.Execute(It.IsAny<object?>()), Times.Never);
    }

    [TestMethod]
    public async Task CreateTaskAsync_CanExecuteStaysTrue_ExecutesCommand()
    {
        var command = new Mock<ICommand>();
        command.Setup(c => c.CanExecute(It.IsAny<object?>())).Returns(true);
        var action = new CommandAction(Guid.NewGuid(), command.Object, "value");

        var task = new CommandActionExecutor().CreateTaskAsync(action, null!, new CancellationTokenSource(), null!);
        Assert.IsNotNull(task);
        await task.Invoke();

        command.Verify(c => c.Execute("value"), Times.Once);
    }
}
