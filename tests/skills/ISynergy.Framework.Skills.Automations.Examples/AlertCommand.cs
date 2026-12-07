using System.Windows.Input;

namespace ISynergy.Framework.Skills.Automations.Examples;

public sealed class AlertCommand : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter)
    {
    }
}
