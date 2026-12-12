using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Commands;
using ISynergy.Framework.Mvvm.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using System.Collections;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// A multiple-selection ViewModel whose select command records how many items it was given.
/// </summary>
public sealed partial class SmokeMultipleSelectionViewModel : ViewModelMultipleSelectionBlade<SmokeItem>
{
    /// <summary>
    /// Initializes the ViewModel and replaces the base select command, which is disabled until a derived type sets it.
    /// </summary>
    public SmokeMultipleSelectionViewModel(ICommonServices commonServices)
        : base(commonServices, NullLogger<ViewModelMultipleSelectionBlade<SmokeItem>>.Instance)
    {
        SelectCommand = new AsyncRelayCommand<object>(
            execute: parameter =>
            {
                ChosenCount = parameter is IEnumerable items ? items.Cast<object>().Count() : 0;
                return Task.CompletedTask;
            },
            canExecute: parameter => parameter is not null);
    }

    /// <summary>
    /// Gets the number of items passed to the select command, or null when it has not run.
    /// </summary>
    public int? ChosenCount { get; private set; }
}
