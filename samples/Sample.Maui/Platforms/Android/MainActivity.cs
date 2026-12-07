using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Activity;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Sample;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    /// <inheritdoc />
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        OnBackPressedDispatcher.AddCallback(this, new FrameworkBackCallback(this));
    }

    /// <summary>
    /// Routes the Android hardware back button through the framework navigation service, so it
    /// walks the shared backstack (modals first) exactly like the header's back button. When there
    /// is nothing to go back to, the callback hands the event back to the platform's default
    /// handling (it closes the app).
    /// </summary>
    private sealed class FrameworkBackCallback(MainActivity activity) : OnBackPressedCallback(true)
    {
        public override void HandleOnBackPressed()
        {
            var navigationService = IPlatformApplication.Current?.Services?.GetService<INavigationService>();

            if (navigationService?.CanGoBack == true)
            {
                _ = navigationService.GoBackAsync();
                return;
            }

            Enabled = false;
            activity.OnBackPressedDispatcher.OnBackPressed();
            Enabled = true;
        }
    }
}
