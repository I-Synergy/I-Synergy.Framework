using Foundation;
using UIKit;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    /// <summary>
    /// Uses the standard opaque title bar so Mac Catalyst matches the native macOS window.
    /// </summary>
    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        var result = base.FinishedLaunching(application, launchOptions);

        // The windows are enumerated per scene (UIApplication.Windows is obsolete on Mac Catalyst 15+).
        foreach (var window in UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>().SelectMany(scene => scene.Windows))
        {
            if (window.WindowScene?.Titlebar is { } titlebar)
            {
                titlebar.TitleVisibility = UITitlebarTitleVisibility.Visible;
                titlebar.Toolbar = null;
            }
        }

        return result;
    }
}
