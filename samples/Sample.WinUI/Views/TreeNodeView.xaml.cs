using Sample.Abstractions;
using Sample.ViewModels;

namespace Sample.Views;

public sealed partial class TreeNodeView : ITreeNodeView
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private TreeNodeViewModel? Vm => DataContext as TreeNodeViewModel;

    public TreeNodeView()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }
}