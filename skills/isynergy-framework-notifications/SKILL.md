---
name: isynergy-framework-notifications
description: "I-Synergy Framework: Use when a server sends messages to the users of its applications, or an application shows them - ISynergy.Framework.AspNetCore.Notifications (server, tables, endpoints and the administrator page), ISynergy.Framework.Notifications.Maui and ISynergy.Framework.Notifications.Blazor (the pop-up), ISynergy.Framework.Notifications.Client (your own user interface) and ISynergy.Framework.Notifications (contracts). Typical requests - tell users to update, announce maintenance, send a message to one user, show a pop-up with OK and later, see who confirmed, send push notifications (FCM, APNs, WNS, Web Push), or explain why a message does not show. Key type names - AddNotificationServer, MapNotifications, ApplyNotifications, INotificationAudienceProvider, INotificationAuditor, INotificationManager, NotificationConsole, UseNotifications, AddWebNotifications, NotificationHost, AddNotificationClient, INotificationPresenter, AddPush, NotificationAppDelegate, NotificationOptIn, ISystemNotifications."
---

# Notifications

## Packages

- `ISynergy.Framework.AspNetCore.Notifications`: the server. Tables in your `DbContext`, endpoints, the live connection, and the `NotificationConsole` page to write and follow messages.
- `ISynergy.Framework.Notifications.Maui`: receives and shows messages in a .NET MAUI application.
- `ISynergy.Framework.Notifications.Blazor`: the same for Blazor WebAssembly.
- `ISynergy.Framework.Notifications.Client`: the logic without a user interface, for another kind of application. Supply an `INotificationPresenter` and an `INotificationStore`.
- `ISynergy.Framework.Notifications`: the shared contracts.

Targets net10.0 and net11.0. `Notifications` and `Notifications.Client` are Native AOT compatible. The server package uses EF Core and Razor components and does not claim it.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). Check the installed package's CHANGELOG entry before relying on a detail below.

<!-- example: notifications.usings -->
```csharp
using ISynergy.Framework.AspNetCore.Notifications.Abstractions;
using ISynergy.Framework.AspNetCore.Notifications.Extensions;
using ISynergy.Framework.AspNetCore.Notifications.Models;
using ISynergy.Framework.Notifications.Blazor.Extensions;
using ISynergy.Framework.Notifications.Enumerations;
using ISynergy.Framework.Notifications.Maui.Extensions;
```

## Server

<!-- example: notifications.server.context -->
```csharp
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyNotifications<AppUser>();
}
```

<!-- example: notifications.server.audiences -->
```csharp
public sealed class AppAudiences(AppDbContext context) : INotificationAudienceProvider
{
    public Task<IReadOnlyList<NotificationApplication>> GetApplicationsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<NotificationApplication>>([new("my-app", "My App")]);

    public Task<NotificationUser?> FindUserAsync(string search, CancellationToken cancellationToken = default) =>
        context.Users
            .Where(user => user.Email == search)
            .Select(user => new NotificationUser(user.Id, user.Email))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<NotificationUser>> GetUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
        await context.Users
            .Where(user => userIds.Contains(user.Id))
            .Select(user => new NotificationUser(user.Id, user.Email))
            .ToListAsync(cancellationToken);
}
```

<!-- example: notifications.server.register -->
```csharp
builder.AddNotificationServer<AppDbContext>(options =>
{
    options.AdministratorPolicy = "Administrator";
    options.AllowedLinkHosts = ["example.com"];
    options.UseAudiences<AppAudiences>();
});
```

<!-- example: notifications.server.pipeline -->
```csharp
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapNotifications();
```

- Add a migration after `ApplyNotifications`. With the user entity as type argument, a deleted account takes its confirmations along.
- `AdministratorPolicy` and `UseAudiences` are required; registration throws without them.
- Access tokens are read with the scheme of the monitor hub, `OpenIddict.Validation.AspNetCore` by default. Set `AuthenticationScheme` for another one, and `UserIdClaimType` when the user is not in `sub`. The identifier must be a GUID.
- `UseRateLimiter` has to be in the pipeline, after the real address of the caller is known behind a proxy.
- A button may only open websites in `AllowedLinkHosts`. Empty allows none.
- `UseAuditor<T>()` records who sent what, before it is saved. An exception from it stops the change.

Reach closed applications through Google, Apple, Microsoft and the browsers:

<!-- example: notifications.server.push -->
```csharp
builder.AddNotificationServer<AppDbContext>(options =>
{
    options.AdministratorPolicy = "Administrator";
    options.UseAudiences<AppAudiences>();
}).AddPush(builder.Configuration.GetSection("Notifications:Push"));
```

Its settings are in the readme of the server package. A service without settings is off. Web Push only needs `Web:Contact`.

Place the page on an interactive server page for administrators:

```razor
<NotificationConsole />
```

Its colors are CSS custom properties that start with `--notifications-`. Or send from code:

<!-- example: notifications.server.send -->
```csharp
var draft = new NotificationDraft
{
    Audience = NotificationAudiences.Application,
    Application = "my-app",
    OlderThanVersion = "3.2.0",
    Action = NotificationActions.Update,
    EndsAt = DateTimeOffset.UtcNow.AddDays(30)
};
draft.Texts["en"] = new NotificationDraftText { Title = "Please update", Body = "This version stops working tonight." };

var result = await notifications.SendAsync(draft, administrator, cancellationToken);
```

`result.Errors` tells what is missing; nothing is sent then. English is always required.

## .NET MAUI

<!-- example: notifications.maui -->
```csharp
builder.UseNotifications(options =>
{
    options.Server = "https://identity.example.com";
    options.Application = "my-app";
    options.StoreUrl = "https://play.google.com/store/apps/details?id=com.example.app";
    options.UseAccessToken((services, cancellationToken) =>
        services.GetRequiredService<IAccount>().GetAccessTokenAsync(cancellationToken));
});
```

It starts with the first window and reads the version itself. The accent is the color resource `Primary`, with `PrimaryForeground` on it. Leave `UseAccessToken` out in an application without accounts.

While the application is closed the system shows the message. Android needs the values of the Firebase project (`options.Firebase`), iOS and Mac Catalyst an `AppDelegate` that derives from `NotificationAppDelegate` plus the `aps-environment` entitlement, and Windows a package from the Microsoft Store.

## Blazor WebAssembly

<!-- example: notifications.blazor -->
```csharp
services.AddWebNotifications(options =>
{
    options.Server = "https://identity.example.com";
    options.Application = "my-app";
    options.Version = "3.2.0";
});
```

```razor
<NotificationHost />
```

Place the host once in the layout; it also starts receiving. Its colors are CSS custom properties that start with `--notification-`. The pop-up offers notifications of the browser for when the page is closed; `NotificationOptIn` is the same button for a page with settings. The server must allow the origin with CORS (methods `GET` and `POST`, headers `NotificationRoutes.RequestHeaders`), and a Content Security Policy must allow the server as `https://` and `wss://` in `connect-src`.

## Behavior that surprises

- OK confirms, later hides for an hour or a day, and opening the application ends a postponement, so the message shows again.
- An update message with `OlderThanVersion` returns every hour until that version is installed, also after the store was opened.
- The live connection holds no content. An application that misses it finds the message when it opens or within a quarter of an hour.
- Confirmations without an account are a count, not people: one person can have several devices.
- No message shows while another dialog of a MAUI application is open.
- An empty `Server` or `Application` turns notifications off without an error; look there first when nothing shows.
- Nothing arrives while the application is closed: the server has no settings for that service in `AddPush`, the user refused, or on iOS the `AppDelegate` does not derive from `NotificationAppDelegate`. A tablet or phone is registered when the application opens.
- A push service only tells that it accepted a message, not that the device showed it.

## Not exhaustive

Every option is described in the readme of its package.
