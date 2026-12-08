using System.Windows.Input;

namespace ISynergy.Framework.Skills.Automations.Examples;

public sealed class AlertCommand : ICommand
{
    private EventHandler? _canExecuteChanged;

    public event EventHandler? CanExecuteChanged
    {
        add => _canExecuteChanged += value;
        remove => _canExecuteChanged -= value;
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter)
    {
    }
}
