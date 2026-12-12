using Sample.ViewModels;

namespace Sample.Views;

/// <summary>
/// Class SelectionTestView. This class cannot be inherited.
/// </summary>
public sealed partial class SelectionTestView : ISynergy.Framework.UI.Controls.View
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private SelectionTestViewModel? Vm => DataContext as SelectionTestViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="SelectionTestView"/> class.
    /// </summary>
    public SelectionTestView()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
