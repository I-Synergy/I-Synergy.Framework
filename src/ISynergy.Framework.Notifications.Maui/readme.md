# I-Synergy Framework Notifications for .NET MAUI

Shows messages from a server with `I-Synergy.Framework.AspNetCore.Notifications` as a pop-up over a .NET MAUI application, on
Android, iOS, Mac Catalyst and Windows.

```csharp
builder.UseNotifications(options =>
{
    options.Server = "https://identity.example.com";
    options.Application = "my-app";
    options.StoreUrl = "https://play.google.com/store/apps/details?id=com.example.app";

    // Only for an application with accounts.
    options.UseAccessToken((services, cancellationToken) =>
        services.GetRequiredService<IMyAccount>().GetAccessTokenAsync(cancellationToken));
});
```

It starts with the first window, knows the version and the platform, and waits until no other dialog
is open.

- The accent is the color resource `Primary` of the application, with `PrimaryForeground` for the text on it.
- The back button of Android asks when to remind, because leaving without an answer means later.
- Returning after five minutes or more (`ReopenedAfter`) counts as opening the application, so a postponed message shows again.

## While the application is closed

When the server can send to the platform, the system shows the message while the application is closed. The application asks the
user for permission once, at a calm moment after the start. Set `SystemNotifications` to `false` to leave it out.

**Android** needs the values of your Firebase project. They are in its `google-services.json` and are not secret; the file itself
is not needed.

```csharp
options.Firebase.ProjectId = "my-project";                 // project_id
options.Firebase.ApplicationId = "1:1234567890:android:ab"; // mobilesdk_app_id
options.Firebase.ApiKey = "AIza...";                       // current_key
options.Firebase.SenderId = "1234567890";                  // project_number
```

The picture in the status bar is a bell. Add a white drawable named `isynergy_notifications` to replace it. Android 6.0 or later
is required.

**iOS and Mac Catalyst** need another base class for the `AppDelegate`, and the right to receive notifications:

```csharp
[Register("AppDelegate")]
public class AppDelegate : NotificationAppDelegate
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
```

Turn on Push Notifications for the identifier of the application at Apple, make the provisioning profile again, and add
`aps-environment` (iOS) or `com.apple.developer.aps-environment` (Mac Catalyst) with the value `production` to the entitlements.

**Windows** needs an application with a package identity (MSIX) from the Microsoft Store. Nothing has to be set in the
application.

While the application is open, it shows the message itself and not the system as well. On a tap of the notification the
application opens and shows the whole message.
