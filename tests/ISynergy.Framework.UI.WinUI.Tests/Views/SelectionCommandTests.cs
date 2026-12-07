using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Windows.Input;

namespace ISynergy.Framework.UI;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class SelectionCommandTests
{
    private sealed partial class FakeCommand : ICommand
    {
        public bool CanExecuteResult { get; set; } = true;
        public List<object?> Executed { get; } = [];
        public object? LastCanExecuteParameter { get; private set; }

        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter)
        {
            LastCanExecuteParameter = parameter;
            return CanExecuteResult;
        }

        public void Execute(object? parameter) => Executed.Add(parameter);

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

        public bool HasSubscribers => CanExecuteChanged is not null;
    }

    [TestMethod]
    public void CanExecute_WithoutTarget_ReturnsFalse()
    {
        var command = new SelectionCommand();

        Assert.IsFalse(command.CanExecute("x"));
    }

    [TestMethod]
    public void Execute_WithoutTarget_DoesNothing()
    {
        var command = new SelectionCommand();

        command.Execute("x");

        Assert.IsFalse(command.CanExecute("x"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void CanExecute_WithTarget_ReturnsTheTargetAnswerForTheParameter(bool targetAnswer)
    {
        var target = new FakeCommand { CanExecuteResult = targetAnswer };
        var command = new SelectionCommand();
        command.Attach(target);

        var result = command.CanExecute("parameter");

        Assert.AreEqual(targetAnswer, result);
        Assert.AreEqual("parameter", target.LastCanExecuteParameter);
    }

    [TestMethod]
    public void Execute_TargetCanExecute_ExecutesTheTargetWithTheParameter()
    {
        var target = new FakeCommand { CanExecuteResult = true };
        var command = new SelectionCommand();
        command.Attach(target);

        command.Execute("parameter");

        Assert.AreSequenceEqual(new object?[] { "parameter" }, target.Executed);
    }

    [TestMethod]
    public void Execute_TargetCannotExecute_DoesNotExecuteTheTarget()
    {
        var target = new FakeCommand { CanExecuteResult = false };
        var command = new SelectionCommand();
        command.Attach(target);

        command.Execute("parameter");

        Assert.IsEmpty(target.Executed);
    }

    [TestMethod]
    public void Attach_WithTarget_RaisesCanExecuteChanged()
    {
        var command = new SelectionCommand();
        object? sender = null;
        var raised = 0;
        command.CanExecuteChanged += (s, _) => { sender = s; raised++; };

        command.Attach(new FakeCommand());

        Assert.AreEqual(1, raised);
        Assert.AreSame(command, sender);
    }

    [TestMethod]
    public void Attach_WithNull_RaisesCanExecuteChangedAndCannotExecute()
    {
        var command = new SelectionCommand();
        command.Attach(new FakeCommand { CanExecuteResult = true });
        var raised = 0;
        command.CanExecuteChanged += (_, _) => raised++;

        command.Attach(null);

        Assert.AreEqual(1, raised);
        Assert.IsFalse(command.CanExecute(null));
    }

    [TestMethod]
    public void Attach_WithoutSubscribers_DoesNotThrow()
    {
        var command = new SelectionCommand();

        command.Attach(new FakeCommand());

        Assert.IsTrue(command.CanExecute(null));
    }

    [TestMethod]
    public void TargetCanExecuteChanged_AfterAttach_RaisesCanExecuteChangedWithSameArguments()
    {
        var target = new FakeCommand();
        var command = new SelectionCommand();
        command.Attach(target);
        var raised = 0;
        command.CanExecuteChanged += (_, _) => raised++;

        target.RaiseCanExecuteChanged();

        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void TargetCanExecuteChanged_TargetNotAttachedAnymore_IsIgnored()
    {
        var first = new FakeCommand();
        var command = new SelectionCommand();
        command.Attach(first);
        command.Attach(new FakeCommand());
        var raised = 0;
        command.CanExecuteChanged += (_, _) => raised++;

        first.RaiseCanExecuteChanged();

        Assert.AreEqual(0, raised);
        Assert.IsFalse(first.HasSubscribers);
    }

    [TestMethod]
    public void TargetCanExecuteChanged_NewTarget_RaisesCanExecuteChanged()
    {
        var command = new SelectionCommand();
        command.Attach(new FakeCommand());
        var second = new FakeCommand();
        command.Attach(second);
        var raised = 0;
        command.CanExecuteChanged += (_, _) => raised++;

        second.RaiseCanExecuteChanged();

        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    public void Execute_AfterReattach_ExecutesOnlyTheNewTarget()
    {
        var first = new FakeCommand();
        var second = new FakeCommand();
        var command = new SelectionCommand();
        command.Attach(first);
        command.Attach(second);

        command.Execute("p");

        Assert.IsEmpty(first.Executed);
        Assert.HasCount(1, second.Executed);
    }
}
