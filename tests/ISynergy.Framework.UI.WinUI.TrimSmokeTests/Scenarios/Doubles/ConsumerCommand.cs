using System.Windows.Input;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// A command a consumer writes for its own XAML. It is <c>partial</c>, which is what lets the WinRT source generator expose it
/// for a Native AOT publish; a command without <c>partial</c> reads as null on a WinRT control.
/// </summary>
public sealed partial class ConsumerCommand : ICommand
{
    /// <summary>
    /// Gets the parameter of the last execution, or null.
    /// </summary>
    public object? LastParameter { get; private set; }

    /// <summary>
    /// Gets the number of executions.
    /// </summary>
    public int ExecutionCount { get; private set; }

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged;

    /// <inheritdoc />
    public bool CanExecute(object? parameter) => true;

    /// <inheritdoc />
    public void Execute(object? parameter)
    {
        LastParameter = parameter;
        ExecutionCount++;
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
