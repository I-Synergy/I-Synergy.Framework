namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// The Windows head. The MAUI application itself is <see cref="TrimSmokeApp"/>, created by <see cref="MauiProgram"/>.
/// </summary>
public partial class App : MauiWinUIApplication
{
    /// <summary>
    /// Initializes the head. The first authored code that runs on Windows.
    /// </summary>
    public App()
    {
        InitializeComponent();
    }

    /// <inheritdoc />
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
