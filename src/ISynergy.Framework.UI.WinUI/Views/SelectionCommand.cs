using System.Windows.Input;

namespace ISynergy.Framework.UI;

/// <summary>
/// A WinRT-visible command that forwards to a ViewModel command, so that a control's <c>Command</c> property can use it.
/// </summary>
/// <remarks>
/// A Native AOT publish cannot create the WinRT <c>ICommand</c> interface for a managed command that the WinRT compiler did not
/// see (the relay commands live in the platform-neutral Mvvm library). The control then reads the command as null. This class
/// is declared <c>partial</c> in this assembly, so the WinRT source generator emits the interface for it.
/// </remarks>
internal sealed partial class SelectionCommand : ICommand
{
    private ICommand? _target;

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged;

    /// <summary>
    /// Forwards to <paramref name="target"/> from now on and raises <see cref="CanExecuteChanged"/>.
    /// </summary>
    /// <param name="target">The ViewModel command, or <c>null</c> when there is none.</param>
    public void Attach(ICommand? target)
    {
        if (_target is not null)
            _target.CanExecuteChanged -= OnTargetCanExecuteChanged;

        _target = target;

        if (_target is not null)
            _target.CanExecuteChanged += OnTargetCanExecuteChanged;

        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public bool CanExecute(object? parameter) => _target?.CanExecute(parameter) ?? false;

    /// <inheritdoc />
    public void Execute(object? parameter)
    {
        if (_target is not null && _target.CanExecute(parameter))
            _target.Execute(parameter);
    }

    private void OnTargetCanExecuteChanged(object? sender, EventArgs e) =>
        CanExecuteChanged?.Invoke(this, e);
}
