using Sample.ViewModels;

namespace Sample.Views;

/// <summary>
/// An empty page that can be used on its own or navigated to within a Frame.
/// </summary>
public sealed partial class ChartsView : ISynergy.Framework.UI.Controls.View
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private ChartsViewModel? Vm => DataContext as ChartsViewModel;

    public ChartsView()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
