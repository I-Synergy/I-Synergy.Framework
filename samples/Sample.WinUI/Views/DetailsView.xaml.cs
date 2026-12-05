// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

using Microsoft.UI.Xaml.Input;

namespace Sample.Views;
/// <summary>
/// An empty window that can be used on its own or navigated to within a Frame.
/// </summary>
public sealed partial class DetailsView
{
    public DetailsView()
    {
        this.InitializeComponent();
    }

    private void DataSummary_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        ViewCommands.Submit(DataContext);
}
