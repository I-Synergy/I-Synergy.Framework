# I-Synergy Framework Notifications Client

Receives messages for the users of an application, decides when to show them, and remembers the answer. It has no user
interface. .NET MAUI and Blazor WebAssembly have their own package with the pop-up; use this one for another kind of
application.

Supply:

- `INotificationPresenter` shows one message and returns what the user did. It opens the page of the extra button itself.
- `INotificationStore` keeps a few small texts on the device.

Register an `ISystemNotifications` as well to reach the user while the application is closed. It returns where a push service
reaches this installation; the package registers that with the server and keeps it right.

```csharp
services.AddNotificationClient<MyPresenter, MyStore>(new NotificationClientOptions
{
    Server = "https://identity.example.com",
    Application = "my-app",
    Version = "1.2.0",
    Platform = NotificationPlatforms.Windows
});
```

Resolve `INotificationService` and call `Start()` when the first window is there, and `Reopened()` when the user returns after
a while.

## Behavior

- **OK** confirms: the message does not return, also not on the other devices of a signed-in user. Without a network the
  confirmation is sent later.
- **Later** hides it for an hour or a day. Opening the application ends that, so it shows again.
- **Update** opens `StoreUrl`. A message for older versions returns after an hour until the new version is installed.
- **Open** opens a web page (https only) and counts as OK.
- Messages show one after another, in the language of the application, or in English when there is no such text.
- Without a server, a network or an account the application simply goes on.
