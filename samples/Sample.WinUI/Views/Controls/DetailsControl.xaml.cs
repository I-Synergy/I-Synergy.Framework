using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.UI.Controls;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Sample.ViewModels;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Sample.Views.Controls;
public sealed partial class DetailsControl : UserControl
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private PivotViewModel? Vm => DataContext as PivotViewModel;

    public DetailsControl()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }

    private void DataSummary_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        ViewCommands.Submit(DataContext);
}
