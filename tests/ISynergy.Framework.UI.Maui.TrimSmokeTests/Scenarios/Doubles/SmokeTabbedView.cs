using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.UI.Controls;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

/// <summary>
/// A concrete <see cref="TabbedView"/>, which is abstract in the library.
/// </summary>
public sealed partial class SmokeTabbedView : TabbedView
{
    /// <summary>
    /// Creates the tabbed view bound to <paramref name="viewModel"/>.
    /// </summary>
    public SmokeTabbedView(IViewModel viewModel)
        : base(viewModel)
    {
    }
}
