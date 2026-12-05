using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Controls;
using ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;
using ISynergy.Framework.UI.Markup;
using ISynergy.Framework.UI.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using System.Collections;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// Scenarios that create the library views, windows and controls, put them into a page and check their bindings.
/// The pages are not attached to a native window, so layout is not measured; bindings, styles and markup are.
/// </summary>
public static class LiveViewScenarios
{
    /// <summary>
    /// Returns the live view scenarios.
    /// </summary>
    public static IEnumerable<SmokeScenario> Scenarios()
    {
        yield return Live("Live: SingleSelectionView binds its title and items", SingleSelectionLoadsAsync);
        yield return Live("Live: SingleSelectionView selection and Select command follow the bindings", SingleSelectionSelectsAsync);
        yield return Live("Live: MultipleSelectionView binds its title and items", MultipleSelectionLoadsAsync);
        yield return Live("Live: MultipleSelectionView selection and Select command follow the bindings", MultipleSelectionSelectsAsync);
        yield return Live("Live: NoteWindow title follows its ViewModel", NoteWindowTitleAsync, RequiresRunningApp: true);
        yield return Live("Live: SingleSelectionWindow and MultipleSelectionWindow titles follow their ViewModels", SelectionWindowTitlesAsync, RequiresRunningApp: true);
        yield return Live("Live: TabbedView title follows its ViewModel", TabbedViewTitleAsync);
        yield return Live("Live: ImageBrowser buttons use the PlatformValues sizes", ImageBrowserSizesAsync);
        yield return Live("Live: ErrorPresenter is visible only while the model has errors", ErrorPresenterVisibilityAsync);
        yield return Live("Live: BusyIndicator properties round-trip", BusyIndicatorPropertiesAsync, RequiresRunningApp: true);
        yield return Live("Live: BusyIndicator.BindToBusyService follows the running application's busy service", BusyIndicatorBindsBusyServiceAsync, RequiresRunningApp: true);
    }

    // The library's XAML refers to resources of the library's Generic dictionary, which must be merged into the
    // application's resources first. A running application provides them; the MSTest host gets one created here.
    private static SmokeScenario Live(string name, Func<Task<string>> body, bool RequiresRunningApp = false) =>
        new(name, true, () =>
        {
            if (RequiresRunningApp)
                SmokeApplicationResources.EnsureLibraryResources();
            return body();
        }, RequiresRunningApp);

    private static List<object> SampleItems() =>
    [
        new SmokeItem { Name = "First" },
        new SmokeItem { Name = "Second" },
        new SmokeItem { Name = "Third" },
    ];

    private static Task<string> SingleSelectionLoadsAsync()
    {
        var viewModel = new SmokeSingleSelectionViewModel(new SmokeCommonServices());
        viewModel.SetItems(SampleItems());

        var view = new SingleSelectionView { ViewModel = viewModel };
        var list = SmokeAssert.NotNull(view.FindByName<CollectionView>("DataSummary"), "DataSummary");

        var grid = SmokeAssert.NotNull(view.Content as Grid, "root Grid");
        var title = SmokeAssert.NotNull(grid.Children[0] as Label, "title Label");
        SmokeAssert.Equal(viewModel.Title, title.Text, "title binding");
        SmokeAssert.Equal(3, list.ItemsSource.Cast<object>().Count(), "items bound from Items");

        return Task.FromResult($"title='{title.Text}', items={list.ItemsSource.Cast<object>().Count()}");
    }

    private static Task<string> SingleSelectionSelectsAsync()
    {
        var viewModel = new SmokeSingleSelectionViewModel(new SmokeCommonServices());
        var items = SampleItems();
        viewModel.SetItems(items);

        var view = new SingleSelectionView { ViewModel = viewModel };
        var list = SmokeAssert.NotNull(view.FindByName<CollectionView>("DataSummary"), "DataSummary");

        // Selecting in the list raises SelectionChanged, which the view forwards to the ViewModel.
        list.SelectedItem = items[1];
        SmokeAssert.Equal<object?>(items[1], viewModel.SelectedItem, "SelectedItem after list selection");

        viewModel.SelectCommand.Execute(viewModel.SelectedItem);
        SmokeAssert.Equal<object?>(items[1], viewModel.Chosen, "item passed to SelectCommand");

        return Task.FromResult($"chosen='{viewModel.Chosen?.Name}'");
    }

    private static Task<string> MultipleSelectionLoadsAsync()
    {
        var viewModel = new SmokeMultipleSelectionViewModel(new SmokeCommonServices());
        viewModel.SetItems(SampleItems());

        var view = new MultipleSelectionView { ViewModel = viewModel };
        var list = SmokeAssert.NotNull(view.FindByName<CollectionView>("DataSummary"), "DataSummary");
        var count = list.ItemsSource.Cast<object>().Count();
        SmokeAssert.Equal(3, count, "items bound from Items");

        return Task.FromResult($"items={count}");
    }

    private static Task<string> MultipleSelectionSelectsAsync()
    {
        var viewModel = new SmokeMultipleSelectionViewModel(new SmokeCommonServices());
        var items = SampleItems();
        viewModel.SetItems(items);

        var view = new MultipleSelectionView { ViewModel = viewModel };
        var list = SmokeAssert.NotNull(view.FindByName<CollectionView>("DataSummary"), "DataSummary");

        list.SelectedItems!.Add(items[0]);
        list.SelectedItems.Add(items[2]);
        SmokeAssert.Equal(2, ((IEnumerable)viewModel.SelectedItem!).Cast<object>().Count(), "SelectedItem count after list selection");

        viewModel.SelectCommand.Execute(viewModel.SelectedItem);
        SmokeAssert.Equal<int?>(2, viewModel.ChosenCount, "items passed to SelectCommand");

        return Task.FromResult($"chosen={viewModel.ChosenCount}");
    }

    private static Task<string> NoteWindowTitleAsync()
    {
        var viewModel = new ISynergy.Framework.Mvvm.ViewModels.NoteViewModel(new SmokeCommonServices(), NullLogger<ISynergy.Framework.Mvvm.ViewModels.NoteViewModel>.Instance);

        var window = new ISynergy.Framework.UI.Windows.NoteWindow { ViewModel = viewModel };
        SmokeAssert.Equal(viewModel.Title, window.Title, "NoteWindow.Title binding");
        return Task.FromResult($"title='{window.Title}'");
    }

    private static Task<string> SelectionWindowTitlesAsync()
    {
        var single = new SmokeSingleSelectionViewModel(new SmokeCommonServices());
        var singleWindow = new ISynergy.Framework.UI.Windows.SingleSelectionWindow { ViewModel = single };
        SmokeAssert.Equal(single.Title, singleWindow.Title, "SingleSelectionWindow title");

        var multiple = new SmokeMultipleSelectionViewModel(new SmokeCommonServices());
        var multipleWindow = new ISynergy.Framework.UI.Windows.MultipleSelectionWindow { ViewModel = multiple };
        SmokeAssert.Equal(multiple.Title, multipleWindow.Title, "MultipleSelectionWindow title");

        return Task.FromResult($"'{singleWindow.Title}', '{multipleWindow.Title}'");
    }

    private static Task<string> TabbedViewTitleAsync()
    {
        var viewModel = new SmokeSingleSelectionViewModel(new SmokeCommonServices());
        var tabbed = new SmokeTabbedView(viewModel);
        SmokeAssert.Equal(viewModel.Title, tabbed.Title, "TabbedView.Title binding");
        return Task.FromResult($"title='{tabbed.Title}'");
    }

    private static Task<string> ImageBrowserSizesAsync()
    {
        var browser = new ImageBrowser();
        var browse = SmokeAssert.NotNull(browser.FindByName<ImageButton>("BrowseButton"), "BrowseButton");

        // The expected values are the same platform choice that the XAML makes through PlatformValues.
        var expected = DeviceInfo.Platform == DevicePlatform.WinUI ? 32d : 50d;
        SmokeAssert.Equal(expected, browse.WidthRequest, "BrowseButton.WidthRequest");
        SmokeAssert.Equal(expected, browse.HeightRequest, "BrowseButton.HeightRequest");
        return Task.FromResult($"button={browse.WidthRequest}");
    }

    private static Task<string> ErrorPresenterVisibilityAsync()
    {
        var model = new SmokeValidatedModel();
        var presenter = new ErrorPresenter { BindingContext = model };
        SmokeAssert.True(!presenter.IsVisible, "hidden without errors");

        model.AddValidationError("Name", "Required");
        SmokeAssert.True(presenter.IsVisible, "visible with an error");

        model.ClearErrors();
        SmokeAssert.True(!presenter.IsVisible, "hidden again after the errors are cleared");
        return Task.FromResult("visible with an error, hidden without");
    }

    private static Task<string> BusyIndicatorPropertiesAsync()
    {
        var indicator = new BusyIndicator
        {
            Message = "Loading",
            IsRunning = true,
            OverlayOpacity = 0.5,
        };

        SmokeAssert.Equal("Loading", indicator.Message, "Message");
        SmokeAssert.True(indicator.IsRunning, "IsRunning");
        SmokeAssert.Equal(0.5, indicator.OverlayOpacity, "OverlayOpacity");
        return Task.FromResult($"message='{indicator.Message}', running={indicator.IsRunning}");
    }

    private static Task<string> BusyIndicatorBindsBusyServiceAsync()
    {
        var busy = Microsoft.Maui.IPlatformApplication.Current!.Services.GetRequiredService<IBusyService>();
        var indicator = new BusyIndicator();
        indicator.BindToBusyService();

        SmokeAssert.Equal(busy.IsBusy, indicator.IsVisible, "IsVisible follows IBusyService.IsBusy");
        return Task.FromResult($"visible={indicator.IsVisible}, busy={busy.IsBusy}");
    }
}
