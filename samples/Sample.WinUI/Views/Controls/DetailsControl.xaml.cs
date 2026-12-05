using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.UI.Controls;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Sample.Views.Controls;
public sealed partial class DetailsControl : UserControl
{
    public DetailsControl()
    {
        this.InitializeComponent();
    }

    private void DataSummary_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        ViewCommands.Submit(DataContext);
}
