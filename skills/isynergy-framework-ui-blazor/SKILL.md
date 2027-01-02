---
name: isynergy-framework-ui-blazor
description: "I-Synergy Framework: Use when a Blazor Server or Blazor WebAssembly app uses ISynergy.Framework.UI.Blazor - the ConfigureServices bootstrapper chain, the Application base class, View<TViewModel> components, command binding, theme, supported cultures, antiforgery-aware HTTP clients, static asset loading and focus helpers. Package - ISynergy.Framework.UI.Blazor (targets net10.0, and net11.0 when the SDK is 11 or later). Typical requests - register the Blazor UI framework, derive Application, bind a command to a button, use IThemeService in a Razor page, create an antiforgery HTTP client, load a static asset, configure supported cultures. Key type names - Application, ApplicationServices, View, IThemeService, IAntiforgeryHttpClientFactory, IStaticAssetService, ICacheStorageService."
---

# UI.Blazor

## Packages

- `ISynergy.Framework.UI.Blazor`: the Blazor UI library. It depends on `ISynergy.Framework.UI` (shared bootstrapping services, theme base) and on `Microsoft.Extensions.Http.Resilience`, `Microsoft.AspNetCore.Components.Web` and `Microsoft.AspNetCore.Components.Authorization`. It ships static JavaScript under `_content/I-Synergy.Framework.UI.Blazor/`.
- The MAUI, WinUI and WPF heads are in `isynergy-framework-ui`. The shared view models and service abstractions are in `isynergy-framework-mvvm`.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). This skill describes the source with the CHANGELOG `Unreleased` entries applied.

Breaking change in `Unreleased`: `ConfigureServices` is a chain. The old overload with five type arguments is gone. Migration: `services.ConfigureServices<Context, CommonServices, ExceptionHandlerService, SettingsService, Resources>(configuration, infoService, action)` becomes `services.ConfigureServices<Resources>(configuration, infoService).UseContext<Context>().UseCommonServices<CommonServices>().UseExceptionHandler<ExceptionHandlerService>().UseSettings<SettingsService>().RegisterTypes(action)`.

The `Application` constructor changed too: it takes seven parameters, with the four services grouped in `ApplicationServices` (see Application below).

Breaking change in `Unreleased`: `IMessengerService`, `IBusyService`, `RequestCancellationService`, `ICommonServices` and `IExceptionHandlerService` are scoped instead of singleton. Migration: register your own services that take one of them as scoped, and resolve them from a scope, not from the root provider.

## Register

`ConfigureServices<TResource>(configuration, infoService)` registers the framework services. The `Use*` calls register the application's own types. `RegisterTypes(action)` runs last. It is the trim- and AOT-safe overload: register views and view models inside `action`. A scanning overload with an assembly and a filter also exists; it is not trim-compatible.

<!-- example: ui-blazor.bootstrap -->
```csharp
services
    .ConfigureServices<ExampleResources>(configuration, infoService)
    .UseContext<ExampleContext>()               // scoped, as TContext and IContext
    .UseCommonServices<ExampleCommonServices>() // scoped, as TCommonServices and ICommonServices
    .UseExceptionHandler<ExampleExceptionHandlerService>()
    .UseSettings<ExampleSettingsService>()      // scoped, as ISettingsService and ILocalSettings, IRoamingSettings, IGlobalSettings
    .RegisterTypes(s =>
    {
        s.TryAddScoped<ExampleService>();
    });
```

- `ConfigureServices` also registers the framework view models, `IThemeService`, `IFormFactorService`, `IStaticAssetService` (typed `HttpClient`), `IAntiforgeryHttpClientFactory` (transient), `IAuthenticationProvider`, and the authorization services.
- The messenger, the busy service, the common services, the exception handler and `RequestCancellationService` are scoped. On Blazor Server a scope is one circuit, so a message reaches only the user who caused it. Do not inject them into a singleton.
- `RegisterTypes(action)` registers the framework view models. The application must register its own views and view models in `action`.
- Then call `ConfigureSupportedCultures(...)` on the service collection.

<!-- example: ui-blazor.cultures -->
```csharp
return services.ConfigureSupportedCultures(CultureInfo.GetCultureInfo("nl"), CultureInfo.GetCultureInfo("de"));
```

Configuration sections, read by hand (a property added later is not bound unless the bootstrapper binds it):

```json
{
  "AnalyticOptions": { "GoogleAnalyticsMeasurementId": "G-XXXX", "MicrosoftClarityProjectId": "abc123" },
  "ClientApplicationOptions": { "ClientId": "<client id>", "Endpoint": "https://api.example.com" }
}
```

Services the framework does not implement for Blazor (register them yourself):

- `IDialogService` and `INavigationService`: `ApplicationServices` takes them, and the repository has no Blazor implementation. Implement or provide them before the first request for `ApplicationServices`.
- `IApplicationLifecycleService`: `ApplicationServices` takes it. The shared `ApplicationLifecycleService` (from `ISynergy.Framework.UI`) can be registered for it.
- `ICacheStorageService` is optional for `IStaticAssetService`. When you register one, `GetAsync` caches through it; without one every `GetAsync` downloads the asset. Nothing in the repository implements it.

The `Sample.Blazor` head registers `INavigationMenuService` and `IThemeService` itself; it has no `Application` subclass.

## Application

`Application` is the abstract base of the head's root component. Its constructor takes `ICommonServices`, `ApplicationServices`, `IExceptionHandlerService`, `IMessengerService`, `IOptions<ApplicationFeatures>`, `IConfiguration`, and `ILogger<Application>`. `ApplicationServices` is a record with `SettingsService`, `DialogService`, `NavigationService` and `LifecycleService`; the container builds it as a scoped service.

<!-- example: ui-blazor.application -->
```csharp
public sealed class ExampleApplication(
    ICommonServices commonServices,
    ApplicationServices applicationServices,
    IExceptionHandlerService exceptionHandlerService,
    IMessengerService messengerService,
    IOptions<ApplicationFeatures> features,
    IConfiguration configuration,
    ILogger<ExampleApplication> logger)
    : Application(commonServices, applicationServices, exceptionHandlerService, messengerService, features, configuration, logger)
{
    protected override Task InitializeApplicationAsync() => Task.CompletedTask;
}
```

What the constructor does, which matters when you derive from it:

- Starts the busy service, sets the process-wide culture from `LocalSettings.Language`, and subscribes to the first-chance, unhandled and unobserved exception events and to the command exception dispatcher. `Dispose` unsubscribes them.
- Shows `ShowInformationMessage`, `ShowWarningMessage` and `ShowErrorMessage` through `IDialogService`.
- Reads `Environment` from configuration and from a `?environment=...` command line argument.

Behavior that surprises:

- The framework never calls `InitializeApplicationAsync()` on this head. Call it yourself, for example from the root component's `OnInitializedAsync`.
- Nothing on this head signals the lifecycle service, so `OnApplicationLoaded` does not run unless your code calls `SignalApplicationLoaded()`.
- The first-chance exception handler passes every first-chance exception of its own circuit to `IExceptionHandlerService`, including exceptions your code catches. Keep the handler quiet for expected exceptions.
- The exception events are process-wide. On Blazor Server the application handles first-chance and command exceptions only when they are raised on its own circuit's synchronization context; unobserved and unhandled exceptions are only logged. In a host with one application per process that does have a synchronization context, override `IsRaisedByThisApplication()` to return `true`.
- Because the culture is set on every construction, a language chosen by one user applies to every circuit on Blazor Server. Use request localization on the server if circuits need different languages.

## View<TViewModel>

`View<TViewModel>` is a component base. The view model is injected (scoped), initialized on first render, and its `PropertyChanged` and command `CanExecuteChanged` events call `StateHasChanged`.

```razor
@page "/counter"
@inherits View<CounterViewModel>
```

- The base disposes the view model when the component is disposed. If another component in the same circuit uses that view model, it is disposed too.
- `IsEnabled` is a parameter with no effect in the framework's `View`.
- `PropertyChanged` and command `CanExecuteChanged` handling marshal `StateHasChanged` to the render thread with `InvokeAsync`, so background work in a view model can raise them.
- For a trimmed or WebAssembly build, implement `ICommandProvider` on the view model. Without it, `View` falls back to reflection.

`LocalizedComponentBase` re-renders when `LocalizedStrings.Default.Changed` fires. A subclass that overrides `OnInitialized` must call `base.OnInitialized()`, and one that overrides `Dispose(bool)` must call the base.

### Command binding

`ComponentExtensions` turns an `ICommand` into a click handler and a `disabled` flag:

<!-- example: ui-blazor.command-binding -->
```csharp
public abstract class CommandComponent : ComponentBase
{
    protected EventCallback<MouseEventArgs> SaveClick(ICommand command) => this.CommandClick(command);

    protected Dictionary<string, object> SaveButton(ICommand command) => this.CommandBinding(command);
}
```

In Razor: `<button @attributes="SaveButton(Command)">Save</button>`. The `disabled` value is computed at render time; `View` re-renders on `CanExecuteChanged`.

## Theme

`IThemeService` (`ISynergy.Framework.Mvvm.Abstractions.Services`) applies the theme by setting `data-theme` and the `--accent-color` CSS variable on the document element through `theme_service_interop.js`. The service reads `LocalSettings.Theme` and `LocalSettings.Color` when it is created, and saves the default accent `#0078D7` if none is set.

<!-- example: ui-blazor.theme -->
```csharp
themeService.SetTheme(Themes.Dark);
```

- `Themes.Default` follows the browser's color scheme and updates when it changes; the choice is saved.
- `ApplyTheme()` runs its JavaScript call without awaiting it. A failure that is not a JavaScript error is not caught there and reaches the unobserved-task handler.

## Focus, antiforgery and static assets

- `IJSRuntime.FocusElementById(id)` focuses an element; failures are ignored.

<!-- example: ui-blazor.focus -->
```csharp
return jsRuntime.FocusElementById("name");
```

- `IAntiforgeryHttpClientFactory.CreateClientAsync(clientName)` returns a named `HttpClient` with the `X-XSRF-TOKEN` header. It reads the token with the JavaScript function `getAntiForgeryToken`, which the host page must define: the package does not ship it. It throws `InvalidOperationException` when the token cannot be read or the page returns none. Register the named client with `IHttpClientFactory`.

<!-- example: ui-blazor.antiforgery -->
```csharp
return factory.CreateClientAsync("authorizedClient");
```

- `IStaticAssetService.GetAsync(url, useCache)` loads a text asset. Pass a relative URL or an absolute URL on the application's own host; other URLs are rejected with `ArgumentException` before any request is sent. It caches through `ICacheStorageService` when one is registered (see Register).

<!-- example: ui-blazor.static-asset -->
```csharp
return assets.GetAsync("/content/terms.html", useCache: false);
```

- `IFormFactorService` returns `"Web"`, and its platform value is the OS version of the process. On Blazor Server that is the server's OS.

## Highlighting assets

`_content/I-Synergy.Framework.UI.Blazor/js/highlight_extensions.js` loads highlight.js 11.6.0 and the Razor grammar from `cdn.jsdelivr.net` with subresource integrity, so a response that differs from the pinned version is not applied. A content security policy must allow that host.

## Scope

This skill covers the bootstrapper, the Application base, the View base, command binding, theme and the interop helpers. It is not exhaustive: the navigation menu base, the cookie consent model, the Fluent UI integration (not a dependency of this library) and the samples are not covered.
