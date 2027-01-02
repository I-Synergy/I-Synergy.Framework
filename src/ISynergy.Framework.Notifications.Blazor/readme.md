# I-Synergy Framework Notifications for Blazor WebAssembly

Shows messages from a server with `I-Synergy.Framework.AspNetCore.Notifications` as a pop-up in a Blazor WebAssembly
application.

```csharp
builder.Services.AddWebNotifications(options =>
{
    options.Server = "https://identity.example.com";
    options.Application = "my-app";
    options.Version = "1.2.0";

    // Only for an application with accounts.
    options.UseAccessToken((services, cancellationToken) =>
        services.GetRequiredService<IMyAccount>().GetAccessTokenAsync(cancellationToken));
});
```

The function is called about once a minute and returns `null` when nobody is signed in. `RequestAccessToken` of Blazor's own
`IAccessTokenProvider` then starts a silent sign-in at the identity server on every call, so look at the authentication state
first and only ask for a token when there is an account.

Place the host once in the layout. That also starts receiving:

```razor
<NotificationHost />
```

The pop-up takes the look of the application through CSS custom properties, for example on `:root`:
`--notification-accent`, `--notification-on-accent`, `--notification-surface`, `--notification-text`, `--notification-line`,
`--notification-radius` and `--notification-font`.

A Content Security Policy has to allow the server in `connect-src`, both as `https://` and as `wss://`, and the server has to
allow the origin of the application with CORS.

Without `StoreUrl`, the button of an update message loads the page again.
