// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

using Sample.ViewModels;

namespace Sample.Views;
/// <summary>
/// An empty window that can be used on its own or navigated to within a Frame.
/// </summary>
public sealed partial class DetailView
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private DetailViewModel? Vm => DataContext as DetailViewModel;

    public DetailView()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
