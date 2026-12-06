using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace ISynergy.Framework.UI.Controls;

/// <summary>
/// Class BaseDialogButtons. This class cannot be inherited.
/// Implements the <see cref="UserControl" />
/// Implements the <see cref="IComponentConnector" />
/// </summary>
/// <seealso cref="UserControl" />
/// <seealso cref="IComponentConnector" />
public sealed partial class BaseDialogButtons : UserControl
{
    /// <summary>
    /// Gets the data context as a dialog view model.
    /// </summary>
    private IDialogViewModel? Dialog => DataContext as IDialogViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseDialogButtons"/> class.
    /// </summary>
    public BaseDialogButtons()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
