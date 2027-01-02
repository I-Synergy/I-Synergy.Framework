# Notifications to application users

**Status:** completed
**Date:** 2027-01-02

## Goal

An administrator sends a message from a server (the identity platform) to everyone, to one application or to one user. Open
applications show a pop-up. OK confirms, later postpones it for an hour or a day, and opening the application shows it again.
Applications only register and configure; all logic is in the framework.

## Decisions

- SignalR is hosted in the application itself, on the existing monitor hub. It only signals that something changed; the
  content comes over HTTP, so a lost signal never loses a message.
- The access token comes from a delegate (`UseAccessToken`), because the applications have different account services.
  Signing in or out is noticed within a minute by the subject of the token, which is never trusted for anything else.
- Postponements live on the device; confirmations of signed-in users live on the server and reach their other devices.
- Lists are sent with `no-store`. A cached older list hid a new message until the next refresh.
- The device keeps an answer for 180 days, also when a list misses the message, so an incomplete list never shows a confirmed
  message again.
- `UI.Blazor` and `UI.Maui` are not needed: the two presenter packages depend on the client package only.
- The MAUI package also targets plain `net10.0` and `net11.0`, so that it can be tested without a device. Apple target
  frameworks are left out on Linux, where their workloads do not exist.

- Notifications of the system go straight from the server to FCM, APNs, WNS and Web Push, without a paid hub in between. An
  application first asks which of them the server can use, so the user is never asked in vain.
- Windows uses the push API of Windows itself with the secret of Partner Center. The push API of the Windows App SDK needs a
  package that self-contained applications do not have.
- `Xamarin.Firebase.Messaging` stays at 125.0.0: newer versions want newer AndroidX packages than .NET MAUI brings along.
- Apple gives the address only to the `AppDelegate`, which is why an application derives it from `NotificationAppDelegate`.
- The service worker has its own narrow scope, so that it never competes with one of the application.

## Verified

- Encryption of Web Push against the example in RFC 8291; the four services with fakes, including refused tokens, removed
  devices and retries.
- The service worker in Chromium: shown with the page closed, not with the page open, and a click opens the page.

- Unit and integration tests, with a real server on a local port and SQLite.
- A trimmed Blazor WebAssembly application on another origin in Chromium: live delivery, postpone, show again after a reload,
  confirm by name and as a count.
- The console in Dutch on a desktop size and in Arabic (right to left, dark) on a phone size.

## Not verified

- Notifications through the real services: they need the accounts and keys of the user.
- The MAUI pop-up on a device or on Windows.
