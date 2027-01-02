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
