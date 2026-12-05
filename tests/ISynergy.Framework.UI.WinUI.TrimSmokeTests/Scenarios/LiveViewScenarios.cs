using ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Collections;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests;

/// <summary>
/// Scenarios that create the library views and windows and put them into a live visual tree. They must run on the UI thread.
/// </summary>
public static class LiveViewScenarios
{
    /// <summary>
    /// Returns the live view scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return new SmokeScenario("Live: SingleSelectionView loads and binds its title, items and theme style", true, SingleSelectionLoadsAsync);
        yield return new SmokeScenario("Live: SingleSelectionView selection and Select command follow the bindings", true, SingleSelectionSelectsAsync);
        yield return new SmokeScenario("Live: MultipleSelectionView loads and binds its items", true, MultipleSelectionLoadsAsync);
        yield return new SmokeScenario("Live: MultipleSelectionView selection and Select command follow the bindings", true, MultipleSelectionSelectsAsync);
        yield return new SmokeScenario("Consumer: a partial command type on Button.Command runs on Execute", true, ConsumerCommandRunsAsync);
        yield return new SmokeScenario("Consumer: a partial collection on ListView.ItemsSource shows its items", true, ConsumerItemsShowAsync);
    }

    private static Task<string> ConsumerCommandRunsAsync()
    {
        var command = new ConsumerCommand();
        var button = new Button();
        var window = Host(button);
        button.Command = command;
        SmokeAssert.NotNull(button.Command, "Button.Command after assignment");

        button.Command.Execute("payload");
        SmokeAssert.Equal(1, command.ExecutionCount, "execution count");
        SmokeAssert.Equal<object?>("payload", command.LastParameter, "parameter passed to Execute");

        window.Close();
        return Task.FromResult($"executions={command.ExecutionCount}");
    }

    private static Task<string> ConsumerItemsShowAsync()
    {
        var items = new ConsumerItems { new SmokeItem { Name = "A" }, new SmokeItem { Name = "B" } };
        var list = new ListView();
        var window = Host(list);
        list.ItemsSource = items;
        list.UpdateLayout();

        SmokeAssert.Equal(2, list.Items.Count, "items shown from the consumer collection");

        window.Close();
        return Task.FromResult($"items={list.Items.Count}");
    }

    private static List<object> SampleItems() =>
    [
        new SmokeItem { Name = "First" },
        new SmokeItem { Name = "Second" },
        new SmokeItem { Name = "Third" },
    ];

    private static Microsoft.UI.Xaml.Window Host(UIElement content)
    {
        var window = new Microsoft.UI.Xaml.Window { Content = content };
        window.Activate();
        return window;
    }

    private static Task<string> SingleSelectionLoadsAsync()
    {
        var viewModel = new SmokeSingleSelectionViewModel(new SmokeCommonServices());
        viewModel.SetItems(SampleItems());

        var view = new ISynergy.Framework.UI.SingleSelectionView();
        var window = Host(view);
        view.ViewModel = viewModel;
        view.UpdateLayout();

        var title = SmokeAssert.NotNull(view.FindName("TextBlockTitle") as TextBlock, "TextBlockTitle");
        var list = SmokeAssert.NotNull(view.FindName("DataSummary") as ListView, "DataSummary");
        SmokeAssert.Equal(viewModel.Title, title.Text, "title binding");
        SmokeAssert.NotNull(title.Style, "TitleTextBlockStyle");
        SmokeAssert.Equal(3, list.Items.Count, "items bound from Items");

        window.Close();
        return Task.FromResult($"title='{title.Text}', items={list.Items.Count}");
    }

    private static Task<string> SingleSelectionSelectsAsync()
    {
        var viewModel = new SmokeSingleSelectionViewModel(new SmokeCommonServices());
        var items = SampleItems();
        viewModel.SetItems(items);

        var view = new ISynergy.Framework.UI.SingleSelectionView();
        var window = Host(view);
        view.ViewModel = viewModel;
        view.UpdateLayout();

        var list = SmokeAssert.NotNull(view.FindName("DataSummary") as ListView, "DataSummary");
        var select = SmokeAssert.NotNull(view.FindName("Select_Button") as Button, "Select_Button");
        // The button carries a WinRT-visible forwarder to SelectCommand. Executing it below proves the forwarding.
        SmokeAssert.NotNull(select.Command, "Select_Button.Command");

        // Changing the list selection raises SelectionChanged, which the view forwards to the ViewModel.
        list.SelectedItem = items[1];
        SmokeAssert.Equal<object?>(items[1], viewModel.SelectedItem, "SelectedItem after list selection");

        // CommandParameter is bound to SelectedItem, so the button carries the selected item to the command.
        SmokeAssert.Equal<object?>(items[1], select.CommandParameter, "CommandParameter binding");
        select.Command.Execute(select.CommandParameter);
        SmokeAssert.Equal<object?>(items[1], viewModel.Chosen, "item passed to SelectCommand");

        window.Close();
        return Task.FromResult($"chosen='{viewModel.Chosen?.Name}'");
    }

    private static Task<string> MultipleSelectionLoadsAsync()
    {
        var viewModel = new SmokeMultipleSelectionViewModel(new SmokeCommonServices());
        viewModel.SetItems(SampleItems());

        var view = new ISynergy.Framework.UI.MultipleSelectionView();
        var window = Host(view);
        view.ViewModel = viewModel;
        view.UpdateLayout();

        var title = SmokeAssert.NotNull(view.FindName("TextBlockTitle") as TextBlock, "TextBlockTitle");
        var list = SmokeAssert.NotNull(view.FindName("DataSummary") as ListView, "DataSummary");
        SmokeAssert.Equal(viewModel.Title, title.Text, "title binding");
        SmokeAssert.Equal(3, list.Items.Count, "items bound from Items");

        window.Close();
        return Task.FromResult($"title='{title.Text}', items={list.Items.Count}");
    }

    private static Task<string> MultipleSelectionSelectsAsync()
    {
        var viewModel = new SmokeMultipleSelectionViewModel(new SmokeCommonServices());
        var items = SampleItems();
        viewModel.SetItems(items);

        var view = new ISynergy.Framework.UI.MultipleSelectionView();
        var window = Host(view);
        view.ViewModel = viewModel;
        view.UpdateLayout();

        var list = SmokeAssert.NotNull(view.FindName("DataSummary") as ListView, "DataSummary");
        var select = SmokeAssert.NotNull(view.FindName("Select_Button") as Button, "Select_Button");
        // The button carries a WinRT-visible forwarder to SelectCommand. Executing it below proves the forwarding.
        SmokeAssert.NotNull(select.Command, "Select_Button.Command");

        list.SelectedItems.Add(items[0]);
        list.SelectedItems.Add(items[2]);
        SmokeAssert.Equal(2, ((IEnumerable)viewModel.SelectedItem!).Cast<object>().Count(), "SelectedItem count after list selection");

        select.Command.Execute(select.CommandParameter);
        SmokeAssert.Equal<int?>(2, viewModel.ChosenCount, "items passed to SelectCommand");

        window.Close();
        return Task.FromResult($"chosen={viewModel.ChosenCount}");
    }

}
