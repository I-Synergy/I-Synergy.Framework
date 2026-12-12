using Sample.ViewModels;

namespace Sample.Views;

/// <summary>
/// Class TestItemsListView. This class cannot be inherited.
/// </summary>
public sealed partial class TestItemsListView : ISynergy.Framework.UI.Controls.View
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private TestItemsListViewModel? Vm => DataContext as TestItemsListViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestItemsListView"/> class.
    /// </summary>
    public TestItemsListView()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}
