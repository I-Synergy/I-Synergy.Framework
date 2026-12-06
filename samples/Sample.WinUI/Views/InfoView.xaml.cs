using Sample.ViewModels;

namespace Sample.Views;

/// <summary>
/// Class InfoView. This class cannot be inherited.
/// </summary>
public sealed partial class InfoView : ISynergy.Framework.UI.Controls.View
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private InfoViewModel? Vm => DataContext as InfoViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="InfoView"/> class.
    /// </summary>
    public InfoView()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
