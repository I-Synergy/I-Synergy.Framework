using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Commands;
using ISynergy.Framework.Mvvm.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// A single-selection ViewModel whose select command records the item it was given.
/// </summary>
public sealed partial class SmokeSingleSelectionViewModel : ViewModelSingleSelectionBlade<SmokeItem>
{
    /// <summary>
    /// Initializes the ViewModel and replaces the base select command, which is disabled until a derived type sets it.
    /// </summary>
    public SmokeSingleSelectionViewModel(ICommonServices commonServices)
        : base(commonServices, NullLogger<ViewModelSingleSelectionBlade<SmokeItem>>.Instance)
    {
        SelectCommand = new AsyncRelayCommand<object>(
            execute: parameter =>
            {
                Chosen = parameter as SmokeItem;
                return Task.CompletedTask;
            },
            canExecute: parameter => parameter is not null);
    }

    /// <summary>
    /// Gets the item passed to the select command, or null when it has not run.
    /// </summary>
    public SmokeItem? Chosen { get; private set; }
}
