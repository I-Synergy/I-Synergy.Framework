using ISynergy.Framework.Automations.Actions;
using ISynergy.Framework.Automations.Extensions;

namespace ISynergy.Framework.Automations.Tests.Extensions;

/// <summary>
/// Tests for <see cref="ActionExtensions.ToTask"/>.
/// </summary>
[TestClass]
public class ActionExtensionsTests
{
    [TestMethod]
    public void ToTask_ScheduledActionInTheFuture_DoesNotThrowWhenStarted()
    {
        var action = new ScheduledAction(Guid.NewGuid())
        {
            ExecutionTime = DateTimeOffset.Now.AddHours(1)
        };

        var task = action.ToTask().Invoke();

        Assert.IsFalse(task.IsCompleted, "A future scheduled action must wait, not complete at once.");
    }

    [TestMethod]
    public void ToTask_ScheduledActionInThePast_CompletesImmediately()
    {
        var action = new ScheduledAction(Guid.NewGuid())
        {
            ExecutionTime = DateTimeOffset.Now.AddHours(-1)
        };

        var task = action.ToTask().Invoke();

        Assert.IsTrue(task.IsCompletedSuccessfully, "An overdue scheduled action must start at once.");
    }

    [TestMethod]
    public void ToTask_UnsupportedAction_ThrowsArgumentException()
    {
        var action = new CommandAction(Guid.NewGuid(), new Moq.Mock<System.Windows.Input.ICommand>().Object);

        Assert.ThrowsExactly<ArgumentException>(() => action.ToTask());
    }
}
