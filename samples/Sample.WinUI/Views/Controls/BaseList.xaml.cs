using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Sample.Views.Controls;

/// <summary>
/// Class BaseList. This class cannot be inherited.
/// </summary>
public sealed partial class BaseList
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BaseList"/> class.
    /// </summary>
    public BaseList()
    {
        this.InitializeComponent();
    }

    private void SearchQuery_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
        ViewCommands.Search(DataContext, sender.Text);

    private void DataSummary_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        ViewCommands.Submit(DataContext);
}
