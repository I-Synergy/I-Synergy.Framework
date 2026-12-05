using ISynergy.Framework.Mvvm.ViewModels;
using Sample.Models;
using System.Windows.Input;

namespace Sample.Views;

/// <summary>
/// Runs the view model commands behind the events of the list views.
/// </summary>
/// <remarks>
/// The views used to do this with <c>EventTriggerBehavior</c> and <c>InvokeCommandAction</c>, which find the event and
/// the command by name through reflection and are not trim-safe. The code-behind reaches the commands through the typed
/// view model base classes instead, and runs a command only when it can execute, as <c>InvokeCommandAction</c> did.
/// </remarks>
internal static class ViewCommands
{
    /// <summary>
    /// Runs the search command of a list view model with the submitted text.
    /// </summary>
    /// <param name="viewModel">The DataContext of the view.</param>
    /// <param name="query">The submitted search text.</param>
    public static void Search(object? viewModel, string? query)
    {
        if (viewModel is ViewModelCollection<TestItem> list)
            Execute(list.SearchCommand, query);
    }

    /// <summary>
    /// Runs the submit command of a view model with its selected item.
    /// </summary>
    /// <param name="viewModel">The DataContext of the view.</param>
    public static void Submit(object? viewModel)
    {
        if (viewModel is ViewModelSelectable<TestItem> selectable)
            Execute(selectable.SubmitCommand, selectable.SelectedItem);
    }

    /// <summary>
    /// Runs a command with the parameter when it can execute.
    /// </summary>
    /// <param name="command">The command to run.</param>
    /// <param name="parameter">The command parameter.</param>
    internal static void Execute(ICommand? command, object? parameter)
    {
        if (command is not null && command.CanExecute(parameter))
            command.Execute(parameter);
    }
}
