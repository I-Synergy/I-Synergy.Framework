using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Windows;
using ISynergy.Framework.Mvvm.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.UI;

/// <summary>
/// Class NoteWindow. This class cannot be inherited.
/// </summary>
public sealed partial class NoteWindow : ISynergy.Framework.UI.Controls.Window, INoteWindow
{
    /// <summary>
    /// Gets the data context as the view model of a note dialog.
    /// </summary>
    private ViewModelDialog<string>? Note => DataContext as ViewModelDialog<string>;

    /// <summary>
    /// Initializes a new instance of the <see cref="NoteWindow"/> class.
    /// </summary>
    public NoteWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Bindings.Update();

        var languageService = Application.Services.GetRequiredService<ILanguageService>();
        PrimaryButtonText = languageService.GetString("Ok");
        SecondaryButtonText = languageService.GetString("Cancel");
    }
}
