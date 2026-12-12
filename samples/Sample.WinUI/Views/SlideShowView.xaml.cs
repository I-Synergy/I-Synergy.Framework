using Sample.ViewModels;

namespace Sample.Views;

/// <summary>
/// Class SlideShowView. This class cannot be inherited.
/// </summary>
public sealed partial class SlideShowView : ISynergy.Framework.UI.Controls.View
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private SlideShowViewModel? Vm => DataContext as SlideShowViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="SlideShowView"/> class.
    /// </summary>
    public SlideShowView()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
