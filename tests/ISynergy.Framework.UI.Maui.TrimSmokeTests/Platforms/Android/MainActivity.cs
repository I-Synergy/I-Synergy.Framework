using Android.App;
using Android.Content.PM;
using Android.OS;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChangeFlags.ScreenSize | ConfigChangeFlags.Orientation | ConfigChangeFlags.UiMode | ConfigChangeFlags.ScreenLayout | ConfigChangeFlags.SmallestScreenSize | ConfigChangeFlags.Density)]
public class MainActivity : MauiAppCompatActivity
{
}
