using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.UI.Controls;
using Microsoft.UI.Xaml;
using Sample.ViewModels;

namespace Sample.Views;

public partial class TestWindow : IWindow
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private TestViewModel? Vm => DataContext as TestViewModel;

    public TestWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }

    // A compiled binding inside an item template cannot reach the window's view model, so the tile gets the
    // command when it loads.
    private void UnitTile_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Tile tile)
            tile.Command = Vm?.SubmitCommand;
    }
}