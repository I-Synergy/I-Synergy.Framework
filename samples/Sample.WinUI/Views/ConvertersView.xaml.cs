using Sample.ViewModels;

namespace Sample.Views;

/// <summary>
/// Class InfoView. This class cannot be inherited.
/// </summary>
public sealed partial class ConvertersView : ISynergy.Framework.UI.Controls.View
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private ConvertersViewModel? Vm => DataContext as ConvertersViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="InfoView"/> class.
    /// </summary>
    public ConvertersView()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
