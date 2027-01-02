# I-Synergy Framework ASP.NET Core Notifications

Sends messages from a server to the users of its applications: to everyone, to one application or to one user. An
administrator writes them on a ready-made page, an open application shows them within seconds, and the page shows who
confirmed.

The applications use `I-Synergy.Framework.Notifications.Maui` or `I-Synergy.Framework.Notifications.Blazor`.

## Registration

Three places in the server application:

```csharp
// 1. The tables, in OnModelCreating of the DbContext. Add a migration afterwards.
modelBuilder.ApplyNotifications<User>();

// 2. The services.
builder.AddNotificationServer<DataContext>(options =>
{
    options.AdministratorPolicy = "Administrator";
    options.AllowedLinkHosts = ["example.com"];
    options.UseAudiences<NotificationAudiences>();
});

// 3. The endpoints, in a pipeline with UseRouting, UseCors, UseAuthentication, UseAuthorization and UseRateLimiter.
app.MapNotifications();
```

`ApplyNotifications<User>()` links confirmations to the accounts, so a deleted account takes them along. Without a user
entity in the same database, call `ApplyNotifications()`.

`UseAudiences` names your `INotificationAudienceProvider`: which applications there are, and how to find a user.

## Notifications while the application is closed

The system of the device or the browser shows a message when the application is closed. It takes one more line, with the
settings of the services you want to use:

```csharp
builder.AddNotificationServer<DataContext>(options => { /* as above */ })
    .AddPush(builder.Configuration.GetSection("Notifications:Push"));
```

```json
"Notifications": {
  "Push": {
    "Google": { "ServiceAccount": "the JSON of the service account" },
    "Apple": {
      "TeamId": "ABCDE12345",
      "KeyId": "FGHIJ67890",
      "PrivateKey": "the text of the .p8 file",
      "BundleIds": { "my-app": "com.example.app" }
    },
    "Windows": {
      "Applications": { "my-app": { "PackageSid": "ms-app://s-1-15-2-...", "ClientSecret": "the secret of the application" } }
    },
    "Web": { "Contact": "https://example.com" }
  }
}
```

- Keep `ServiceAccount`, `PrivateKey` and `ClientSecret` in a secret store. Nothing of them reaches an application or the log.
- A service without settings is simply off, and an application then never asks its user for permission.
- Google: a service account of the Firebase project with permission to send messages.
- Apple: a key for the Apple Push Notification service. `UseSandbox` is for builds that are signed for development.
- Windows: the Package SID and the secret of the application in Partner Center. It needs an application with a package
  identity (MSIX).
- Web: no account is needed. The server makes its own key and keeps it in the table `notification_keys`, protected with the data
  protection of ASP.NET Core; share those keys between instances. `Contact` is an address where the makers of the browsers
  reach you.
- The applications register their device by themselves. The table `notification_devices` holds the address, the application, the
  platform, the version and the language, and the user when somebody is signed in. A device that was not seen for
  `RetentionPeriod`, or that the service no longer knows, is removed.
- The page shows to how many devices a message was sent. A service does not tell whether the device showed it.

## The page

Place the component on a page with interactive server rendering:

```razor
<NotificationConsole />
```

It is available in English, Dutch, German, French, Spanish and Arabic, follows the language of the request, and only shows
something to a user who meets `AdministratorPolicy`. Every action checks that again.

It takes the look of the application through CSS custom properties on an element around it:

```css
.console {
  --notifications-accent: var(--brand);
  --notifications-on-accent: white;
  --notifications-surface: var(--surface);
  --notifications-text: var(--text);
  --notifications-muted: var(--muted);
  --notifications-line: var(--line);
  --notifications-danger: var(--danger);
  --notifications-ok: var(--ok);
  --notifications-radius: 8px;
}
```

Everything the page does is also available in code through `INotificationManager`.

## Options

| Option | Default | Meaning |
|---|---|---|
| `AdministratorPolicy` | required | The authorization policy of who may send |
| `UseAudiences<T>()` | required | Your source of applications and users |
| `UseAuditor<T>()` | none | Records who sent or withdrew what, before it is saved. An exception stops the change |
| `AuthenticationScheme` | that of the monitor hub | The scheme that reads the access tokens of the applications |
| `UserIdClaimType` | `sub` | The claim with the identifier of the user, a GUID |
| `Languages` | en, nl, de, fr, es, ar | The languages a message can be written in; English is always required |
| `AllowedLinkHosts` | none | The websites a button may open, including their subdomains |
| `RetentionPeriod` | 180 days | How long an ended message and its confirmations are kept |
| `RequestsPerMinute` | 300 | The limit per network address; an IPv6 network of 64 bits counts as one |
| `CorsPolicy` | the default policy | The policy for browser applications on another origin |

## Browser applications on another origin

The browser asks permission for the routes in `NotificationRoutes`. A CORS policy needs the origin of the application, the
methods `GET` and `POST`, and the headers in `NotificationRoutes.RequestHeaders`. A policy provider that decides per path can
ask `NotificationRoutes.Contains(path)`.

A browser cannot send a header with a WebSocket, so SignalR puts the access token in the address of that one request. Keep
the query string out of the logs of the server and of proxies in front of it.

## How it works

- The live connection is the monitor hub of `I-Synergy.Framework.AspNetCore.Monitoring`, hosted in the application itself. It
  only says that something changed; the application then fetches the list. A lost signal therefore never loses a message: the
  application also looks when it opens and every quarter of an hour.
- `AddNotificationServer` configures that hub to accept connections without an account and tokens without a tenant.
- With an access token a confirmation is stored by name. Without one it only raises a count, which is approximate: one person
  can have several devices.
- With several instances of the server, an application connected to another instance sees a message at its next refresh.
