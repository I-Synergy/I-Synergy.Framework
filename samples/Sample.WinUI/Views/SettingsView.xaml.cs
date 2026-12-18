using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Core.Enumerations;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Sample.ViewModels;

namespace Sample.Views;

public partial class SettingsView : IView
{
    /// <summary>
    /// Gets the data context as the type the compiled bindings (x:Bind) read.
    /// </summary>
    private SettingsViewModel? Vm => DataContext as SettingsViewModel;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("SonarAnalyzer.CSharp", "S2325", Justification = "Called from XAML through x:Bind, which needs an instance method here.")]
    private object ThemeItem(Themes theme) => theme;

    // The combo box reports no selection while its items are replaced; a compiled two-way binding to the
    // enumeration itself would unbox that null.
    private void SelectThemeItem(object? item)
    {
        if (item is Themes theme && Vm is { } viewModel)
            viewModel.SelectedTheme = theme;
    }

    public SettingsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();
        Loaded += (_, _) => UpdateAccentSelection();
    }

    private void OnAccentClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string color } && DataContext is SettingsViewModel viewModel)
        {
            viewModel.SelectedAccentColor = color;
            UpdateAccentSelection();
        }
    }

    private void UpdateAccentSelection()
    {
        if (DataContext is not SettingsViewModel viewModel)
            return;

        UpdateSwatch(AccentTeal, viewModel.SelectedAccentColor);
        UpdateSwatch(AccentBlue, viewModel.SelectedAccentColor);
        UpdateSwatch(AccentGreen, viewModel.SelectedAccentColor);
        UpdateSwatch(AccentOrange, viewModel.SelectedAccentColor);
    }

    private static void UpdateSwatch(Button button, string? selectedColor)
    {
        var isSelected = string.Equals(button.Tag as string, selectedColor, StringComparison.OrdinalIgnoreCase);
        button.BorderBrush = new SolidColorBrush(Colors.White);
        button.BorderThickness = new Thickness(isSelected ? 3 : 0);
    }
}
