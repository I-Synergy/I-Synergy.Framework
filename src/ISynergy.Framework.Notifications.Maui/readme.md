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

Nothing else is needed. It starts with the first window, knows the version and the platform, and waits until no other dialog
is open.

- The accent is the color resource `Primary` of the application, with `PrimaryForeground` for the text on it.
- The back button of Android asks when to remind, because leaving without an answer means later.
- Returning after five minutes or more (`ReopenedAfter`) counts as opening the application, so a postponed message shows again.

It shows messages while the application is open. Notifications of the operating system for a closed application are not part of
this package yet.
