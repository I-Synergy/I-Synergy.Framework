using ISynergy.Framework.Core.Models;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.ViewModels;
using ISynergy.Framework.UI.Abstractions.Views;
using ISynergy.Framework.UI.Controls;
using ISynergy.Framework.UI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Sample.Models;
using Sample.ViewModels;
using Sample.Views;
using System.Text;

namespace Sample.Diagnostics;

/// <summary>
/// Part of the opt-in startup diagnostics: logs what the controls of an opened page, blade or dialog show, and writes
/// through two-way bindings, so that a binding that silently does nothing is visible in the log.
/// </summary>
internal static class BindingDiagnostics
{
    private const int SettleMilliseconds = 700;
    private const string ContentTag = "CONTENT";
    private const string TwoWayTag = "TWOWAY";

    /// <summary>
    /// Logs the state of the controls of the main window (page, shell and blades), then exercises the two-way
    /// bindings of the page that is open.
    /// </summary>
    /// <param name="name">The name of the page.</param>
    /// <param name="cancellationToken">Cancels the wait for layout.</param>
    public static async Task InspectAsync(string name, CancellationToken cancellationToken)
    {
        await Task.Delay(SettleMilliseconds, cancellationToken);

        if (Application.MainWindow?.Content is not DependencyObject root)
            return;

        StartupDiagnostics.Write(ContentTag, $"{name}: {Describe(root)}");

        try
        {
            await ExerciseAsync(root, cancellationToken);
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Write("TWOWAY FAILED", $"{name}: {ex}");
        }
    }

    /// <summary>
    /// Logs for each realized navigation menu container of the shell whether its click handler can resolve the
    /// navigation item. The page walk runs commands directly, so it does not cover the path from a menu entry to its
    /// command. The footer item list of the sample is empty, so a probe item is added to it for the check.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait for the menu.</param>
    public static async Task InspectNavigationMenuAsync(CancellationToken cancellationToken)
    {
        NavigationItem? probe = null;
        ShellViewModel? shell = null;

        try
        {
            var containers = new List<(NavigationViewItem Container, NavigationItem Item)>();
            var expected = new List<NavigationItem>();

            // The shell fills and realizes its menu after it is presented.
            for (var attempt = 0; attempt < 50; attempt++)
            {
                await Task.Delay(100, cancellationToken);

                if (Application.MainWindow?.Content is not DependencyObject root
                    || Find<ShellView>(root).FirstOrDefault() is not { DataContext: ShellViewModel viewModel } view
                    || viewModel.PrimaryItems is not { Count: > 0 } primary
                    || viewModel.SecondaryItems is not { } secondary)
                    continue;

                if (probe is null)
                {
                    shell = viewModel;
                    probe = new NavigationItem("Footer probe", primary[0].Icon, primary[0].Color, primary[0].Command);
                    secondary.Add(probe);
                    continue;
                }

                expected = primary.Concat(secondary).ToList();
                containers = Find<NavigationViewItem>(view)
                    .Select(container => (Container: container, Item: expected.FirstOrDefault(item => item.Name == container.Content as string)!))
                    .Where(entry => entry.Item is not null)
                    .ToList();

                if (containers.Count >= expected.Count)
                    break;
            }

            var resolved = 0;

            foreach (var (container, item) in containers)
            {
                var matches = ReferenceEquals(ShellView.ResolveNavigationItem(container), item);

                if (matches)
                    resolved++;

                var list = ReferenceEquals(item, probe) ? "footer" : "primary";
                StartupDiagnostics.Write(matches ? "NAV MENU OK" : "NAV MENU FAILED",
                    $"{list} '{item.Name}' click handler resolves its item={matches}, container DataContext={container.DataContext?.GetType().Name ?? "(null)"}");
            }

            var complete = expected.Count > 0 && containers.Count == expected.Count && resolved == expected.Count;
            StartupDiagnostics.Write(complete ? "NAV MENU DONE" : "NAV MENU FAILED",
                $"items={expected.Count}, realized containers={containers.Count}, resolved={resolved}");
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Write("NAV MENU FAILED", ex.ToString());
        }
        finally
        {
            if (probe is not null)
                shell?.SecondaryItems?.Remove(probe);
        }
    }

    /// <summary>
    /// Opens the pages, blades and dialogs that the page walk does not cover.
    /// </summary>
    /// <param name="navigation">The navigation service.</param>
    /// <param name="services">The service provider.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    public static async Task InspectRemainingViewsAsync(INavigationService navigation, IServiceProvider services, CancellationToken cancellationToken)
    {
        await RunAsync($"{nameof(SlideShowViewModel)} after the first slide", async () =>
        {
            await navigation.NavigateAsync<SlideShowViewModel>();

            // The slide show selects its first image after five seconds.
            await Task.Delay(TimeSpan.FromSeconds(6), cancellationToken);
            await InspectAsync(nameof(SlideShowViewModel), cancellationToken);

            while (navigation.CanGoBack)
                await navigation.GoBackAsync();
        });

        await RunAsync(nameof(PivotViewModel), async () =>
        {
            await navigation.NavigateAsync<PivotViewModel>();
            await InspectAsync(nameof(PivotViewModel), cancellationToken);

            while (navigation.CanGoBack)
                await navigation.GoBackAsync();
        });

        await RunAsync(nameof(AuthenticationViewModel), async () =>
        {
            await navigation.NavigateAsync<AuthenticationViewModel>();
            await InspectAsync(nameof(AuthenticationViewModel), cancellationToken);

            while (navigation.CanGoBack)
                await navigation.GoBackAsync();
        });

        await RunAsync("detail blades", async () =>
        {
            var blades = services.GetRequiredService<IBladeService>();
            var host = services.GetRequiredService<BladeHostViewModel>();
            var item = new TestItem { Id = 42, Description = "Diagnostic item" };

            await InspectBladeAsync<DetailViewModel>(blades, host, item, cancellationToken);
            await InspectBladeAsync<DetailAViewModel>(blades, host, item, cancellationToken);
            await InspectBladeAsync<DetailBViewModel>(blades, host, item, cancellationToken);
            await InspectBladeAsync<DetailCViewModel>(blades, host, item, cancellationToken);
        });

        var dialogs = services.GetRequiredService<IDialogService>();

        await RunAsync(nameof(TestViewModel), () => InspectDialogAsync<TestViewModel, object>(nameof(TestViewModel),
            initialization => dialogs.ShowDialogAsync<TestWindow, TestViewModel, object>(_ => Task.CompletedTask, initialization: initialization),
            cancellationToken));

        await RunAsync(nameof(ForgotPasswordViewModel), () => InspectDialogAsync<ForgotPasswordViewModel, bool>(nameof(ForgotPasswordViewModel),
            initialization => dialogs.ShowDialogAsync<ISynergy.Framework.Mvvm.Abstractions.Windows.IForgotPasswordWindow, ForgotPasswordViewModel, bool>(_ => Task.CompletedTask, initialization: initialization),
            cancellationToken));

        await RunAsync(nameof(NoteViewModel), () => InspectDialogAsync<NoteViewModel, string>(nameof(NoteViewModel),
            initialization => dialogs.ShowDialogAsync<ISynergy.Framework.Mvvm.Abstractions.Windows.INoteWindow, NoteViewModel, string>("Diagnostic note", _ => Task.CompletedTask, initialization: initialization),
            cancellationToken));

        StartupDiagnostics.Write("EXTRA VIEWS DONE", "pivot, authentication, detail blades, dialogs");
    }

    private static async Task RunAsync(string name, Func<Task> action)
    {
        try
        {
            await action();
            StartupDiagnostics.Write("EXTRA OK", name);
        }
        catch (Exception ex)
        {
            StartupDiagnostics.Write("EXTRA FAILED", $"{name}: {ex}");
        }
    }

    private static async Task InspectBladeAsync<TViewModel>(IBladeService blades, BladeHostViewModel host, TestItem item, CancellationToken cancellationToken)
        where TViewModel : class, IViewModelBlade<TestItem>
    {
        TViewModel? blade = null;
        await blades.OpenBladeAsync<TViewModel, TestItem>(host, item, initialization: vm => blade = vm);
        await InspectAsync(typeof(TViewModel).Name, cancellationToken);
        blade?.OnClosed(EventArgs.Empty);
        await Task.Delay(200, cancellationToken);
    }

    private static async Task InspectDialogAsync<TViewModel, TEntity>(string name, Func<Action<TViewModel>, Task> show, CancellationToken cancellationToken)
        where TViewModel : class, IViewModelDialog<TEntity>
    {
        TViewModel? viewModel = null;
        var shown = show(vm => viewModel = vm);

        await Task.Delay(SettleMilliseconds * 2, cancellationToken);

        if (Application.MainWindow?.Content is FrameworkElement { XamlRoot: { } xamlRoot })
        {
            foreach (var popupChild in VisualTreeHelper.GetOpenPopupsForXamlRoot(xamlRoot).Select(popup => popup.Child))
                await InspectPopupChildAsync(name, popupChild, viewModel, cancellationToken);
        }

        if (viewModel is not null)
            await viewModel.CloseAsync();

        await Task.WhenAny(shown, Task.Delay(3000, cancellationToken));
    }

    private static async Task InspectPopupChildAsync(string name, object? popupChild, object? viewModel, CancellationToken cancellationToken)
    {
        if (popupChild is DependencyObject child)
            StartupDiagnostics.Write(ContentTag, $"{name} dialog: {Describe(child)}");

        if (popupChild is ContentDialog dialog)
            StartupDiagnostics.Write(ContentTag, $"{name} dialog title='{dialog.Title}' primaryCommand={dialog.PrimaryButtonCommand is not null} primaryParameter='{dialog.PrimaryButtonCommandParameter}' secondaryCommand={dialog.SecondaryButtonCommand is not null}");

        if (popupChild is DependencyObject box && Find<TextBox>(box).FirstOrDefault() is { } textBox && viewModel is NoteViewModel note)
        {
            textBox.Text = "typed note";
            await Task.Delay(100, cancellationToken);
            StartupDiagnostics.Write(TwoWayTag, $"note text -> view model='{note.SelectedItem}'");
        }

        if (popupChild is DependencyObject tiles && Find<Tile>(tiles).FirstOrDefault() is { } tile)
            StartupDiagnostics.Write(ContentTag, $"{name} first tile command={tile.Command is not null} parameter={tile.CommandParameter?.GetType().Name}");
    }

    private static async Task ExerciseAsync(DependencyObject root, CancellationToken cancellationToken)
    {
        await ExerciseValidationAsync(root, cancellationToken);
        await ExerciseConvertersAsync(root, cancellationToken);
        await ExerciseListAsync(root, cancellationToken);
        await ExerciseTreeAsync(root, cancellationToken);
        ExerciseSettings(root);
        await ExerciseAuthenticationAsync(root, cancellationToken);
    }

    private static async Task ExerciseValidationAsync(DependencyObject root, CancellationToken cancellationToken)
    {
        if (Find<ValidationView>(root).FirstOrDefault() is { DataContext: ValidationViewModel validation } validationView)
        {
            var test = Find<TextBox>(validationView).First(box => box.Header as string == "Test:");
            test.Text = "abc";
            var length = Find<RadioButton>(validationView).First(button => button.Content as string == "Length > 3");
            length.IsChecked = true;
            validation.Validate();
            await Task.Delay(300, cancellationToken);
            StartupDiagnostics.Write(TwoWayTag, $"validation Test='{validation.Test}' IsLengthCheck={validation.IsLengthCheck}");

            if (Find<ErrorPresenter>(validationView).FirstOrDefault() is { } presenter)
                StartupDiagnostics.Write(TwoWayTag, $"error presenter visibility={presenter.Visibility} {Describe(presenter)}");

            test.Text = "abcdef";
            validation.Validate();
            await Task.Delay(300, cancellationToken);

            if (Find<ErrorPresenter>(validationView).FirstOrDefault() is { } cleared)
                StartupDiagnostics.Write(TwoWayTag, $"error presenter after valid input visibility={cleared.Visibility}");
        }
    }

    private static async Task ExerciseConvertersAsync(DependencyObject root, CancellationToken cancellationToken)
    {
        if (Find<ConvertersView>(root).FirstOrDefault() is { DataContext: ConvertersViewModel converters } convertersView)
        {
            var boxes = Find<NumberBox>(convertersView).ToList();
            boxes[0].Value = 7;
            boxes[1].Value = 12.5;
            await Task.Delay(200, cancellationToken);
            StartupDiagnostics.Write(TwoWayTag, $"converters IntegerValue={converters.IntegerValue} DecimalValue={converters.DecimalValue} {Describe(convertersView)}");
        }
    }

    private static async Task ExerciseListAsync(DependencyObject root, CancellationToken cancellationToken)
    {
        if (Find<TestItemsListView>(root).FirstOrDefault() is { DataContext: TestItemsListViewModel list } listView)
        {
            var combos = Find<ComboBox>(listView).ToList();

            foreach (var combo in combos)
                combo.SelectedIndex = 1;

            if (Find<ListView>(listView).FirstOrDefault() is { Items.Count: > 1 } items)
                items.SelectedIndex = 1;

            await Task.Delay(200, cancellationToken);
            StartupDiagnostics.Write(TwoWayTag, $"list SelectedYear={list.SelectedYear?.Value} SelectedQueryType={list.SelectedQueryType} SelectedItem={list.SelectedItem?.Id}");

            if (Find<BaseMenu>(listView).FirstOrDefault() is { } menu)
                StartupDiagnostics.Write(TwoWayTag, $"menu commands={string.Join(',', menu.PrimaryCommands.OfType<AppBarButton>().Select(button => $"{button.Label}:{button.Command is not null}:{button.CommandParameter is not null}"))}");
        }
    }

    private static async Task ExerciseTreeAsync(DependencyObject root, CancellationToken cancellationToken)
    {
        if (Find<TreeNodeView>(root).FirstOrDefault() is { DataContext: TreeNodeViewModel tree } treeView
            && Find<TreeView>(treeView).FirstOrDefault() is { } control)
        {
            control.SelectedItem = tree.Publication[0];
            await Task.Delay(200, cancellationToken);
            StartupDiagnostics.Write(TwoWayTag, $"tree SelectedItem='{tree.SelectedItem?.Data?.Title}' textbox='{Find<TextBox>(treeView).FirstOrDefault()?.Text}'");
        }
    }

    private static void ExerciseSettings(DependencyObject root)
    {
        if (Find<SettingsView>(root).FirstOrDefault() is { DataContext: SettingsViewModel settings } settingsView)
        {
            var combos = Find<ComboBox>(settingsView).ToList();
            StartupDiagnostics.Write(TwoWayTag, $"settings language combo='{combos.FirstOrDefault()?.SelectedItem}' model='{settings.SelectedLanguage}', theme combo='{combos.ElementAtOrDefault(1)?.SelectedItem}' model='{settings.SelectedTheme}'");
        }
    }

    private static async Task ExerciseAuthenticationAsync(DependencyObject root, CancellationToken cancellationToken)
    {
        if (Find<AuthenticationView>(root).FirstOrDefault() is { DataContext: AuthenticationViewModel authentication } authenticationView)
        {
            var box = Find<PasswordBox>(authenticationView).FirstOrDefault();

            if (box is not null)
            {
                box.Password = "diagnostic-input";
                await Task.Delay(200, cancellationToken);
                StartupDiagnostics.Write(TwoWayTag, $"authentication password reaches the view model={authentication.Password == box.Password || authentication.Registration_Password == box.Password}");
            }
        }
    }

    private static string Describe(DependencyObject root)
    {
        var text = new StringBuilder();
        var count = 0;

        foreach (var element in Find<FrameworkElement>(root))
        {
            if (element.Visibility != Visibility.Visible)
                continue;

            var line = element switch
            {
                TextBox box => $"TextBox[{box.Header}]='{box.Text}'",
                NumberBox number => $"NumberBox={number.Value}",
                ComboBox combo => $"ComboBox items={combo.Items.Count} index={combo.SelectedIndex}",
                ListViewBase list => $"{list.GetType().Name} items={list.Items.Count}",
                TreeView tree => $"TreeView roots={(tree.ItemsSource as System.Collections.ICollection)?.Count}",
                Tile tile => $"Tile '{tile.Title}' command={tile.Command is not null}",
                AppBarButton button => $"AppBarButton '{button.Label}' command={button.Command is not null}",
                ToggleButton toggle => $"{toggle.GetType().Name} checked={toggle.IsChecked}",
                Button { Command: not null } button => $"Button '{button.Content as string}' command=True",
                TextBlock block when !string.IsNullOrWhiteSpace(block.Text) => $"'{block.Text}'",
                ImageView image => $"ImageView source={image.Source is not null}",
                _ => null
            };

            if (line is null)
                continue;

            text.Append(line).Append("; ");

            if (++count >= 90)
                break;
        }

        return text.ToString();
    }

    private static IEnumerable<T> Find<T>(DependencyObject root)
        where T : class
    {
        if (root is T match)
            yield return match;

        var count = VisualTreeHelper.GetChildrenCount(root);

        for (var index = 0; index < count; index++)
        {
            foreach (var child in Find<T>(VisualTreeHelper.GetChild(root, index)))
                yield return child;
        }
    }
}
