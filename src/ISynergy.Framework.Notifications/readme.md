# I-Synergy Framework Notifications

The contracts for messages from a server to the users of its applications, shared by both sides: `NotificationMessage`, the
lists, the routes and the JSON source generation context. It has no dependencies and is Native AOT compatible.

You normally do not reference it yourself:

- The server uses `I-Synergy.Framework.AspNetCore.Notifications`.
- A .NET MAUI application uses `I-Synergy.Framework.Notifications.Maui`.
- A Blazor WebAssembly application uses `I-Synergy.Framework.Notifications.Blazor`.
- Another kind of application uses `I-Synergy.Framework.Notifications.Client`.
