using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using System.Windows.Input;

namespace ISynergy.Framework.UI;

/// <summary>
/// Runs the ViewModel commands behind the events of the selection views.
/// </summary>
/// <remarks>
/// The views used to do this with <c>EventTriggerBehavior</c> and <c>InvokeCommandAction</c>, which find the event and
/// the command by name through reflection and are therefore not trim-safe. The members are reached through the
/// selection ViewModel interfaces instead.
/// </remarks>
internal static class SelectionViewCommands
{
    /// <summary>
    /// Runs the refresh command with the search text, if the ViewModel has one and it can execute.
    /// </summary>
    /// <param name="viewModel">The ViewModel of the view.</param>
    /// <param name="query">The search text.</param>
    public static void Refresh(object? viewModel, string? query)
    {
        if (viewModel is ISelectionViewModel selection)
            Execute(selection.RefreshCommand, query);
    }

    /// <summary>
    /// Runs the select command with the ViewModel's selected item, if it can execute.
    /// </summary>
    /// <param name="viewModel">The ViewModel of the view.</param>
    public static void Select(object? viewModel)
    {
        switch (viewModel)
        {
            case ISelectionViewModel selection:
                Execute(selection.SelectCommand, selection.SelectedItem);
                break;
            case ISingleSelectionViewModel single:
                Execute(single.SelectCommand, single.SelectedItem);
                break;
            case IMultipleSelectionViewModel multiple:
                Execute(multiple.SelectCommand, multiple.SelectedItem);
                break;
        }
    }

    private static void Execute(ICommand? command, object? parameter)
    {
        if (command is not null && command.CanExecute(parameter))
            command.Execute(parameter);
    }
}
