using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using ISynergy.Framework.UI.Converters;
using Sample.Enumerations;
using Sample.ViewModels;

namespace Sample.Views.Controls;

/// <summary>
/// Class BaseList. This class cannot be inherited.
/// </summary>
public sealed partial class BaseList
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private TestItemsListViewModel? Vm => DataContext as TestItemsListViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseList"/> class.
    /// </summary>
    public BaseList()
    {
        this.InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
    }

    private static readonly QueryTypes[] _queryTypes = Enum.GetValues<QueryTypes>();

    /// <summary>
    /// Gets the display names of the query types, in the order of the enumeration values. The combo box binds to
    /// these strings and selects by index, because a display member path needs reflection under Native AOT.
    /// </summary>
    private List<string> QueryTypeNames { get; } = _queryTypes.Select(value => EnumToArrayConverter.GetDescription(value)).ToList();

    [System.Diagnostics.CodeAnalysis.SuppressMessage("SonarAnalyzer.CSharp", "S2325", Justification = "Called from XAML through x:Bind, which needs an instance method here.")]
    private int QueryTypeIndex(QueryTypes queryType) => Array.IndexOf(_queryTypes, queryType);

    private void SelectQueryType(int index)
    {
        if (Vm is { } viewModel && index >= 0 && index < _queryTypes.Length)
            viewModel.SelectedQueryType = _queryTypes[index];
    }

    private void SearchQuery_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
        ViewCommands.Search(DataContext, sender.Text);

    private void DataSummary_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        ViewCommands.Submit(DataContext);
}
