using Sample.ViewModels;

namespace Sample.Views;

/// <summary>
/// Validation sample view.
/// </summary>
public sealed partial class ValidationView : ISynergy.Framework.UI.Controls.View
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private ValidationViewModel? Vm => DataContext as ValidationViewModel;

    /// <summary>
    /// Default constructor.
    /// </summary>
    public ValidationView()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
