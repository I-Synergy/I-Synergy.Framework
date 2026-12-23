---
name: isynergy-framework-ui
description: "I-Synergy Framework: Use when a .NET MAUI, WinUI 3 or WPF app is wired with ISynergy.Framework.UI and its head packages - the ConfigureServices bootstrapper chain, the Application base class, dialog and navigation implementations, theme, token storage, file download, single instance, application lifecycle, and configuration keys. Packages - ISynergy.Framework.UI (shared), ISynergy.Framework.UI.Maui, ISynergy.Framework.UI.WinUI, ISynergy.Framework.UI.WPF. Not for Blazor (use ui-blazor). Typical requests - set up the MAUI or WinUI or WPF bootstrapper, UseContext, UseSettings, RegisterTypes, ApplicationFeatures, ClientApplicationOptions, DownloadFileAsync, ITokenStorageService, IThemeService on a desktop or mobile head."
---

# UI (MAUI, WinUI, WPF)

## Packages

- `ISynergy.Framework.UI`: shared code. Application lifecycle, token storage, download, the base dialog, navigation, blade and theme services, options, and language extensions. Targets net10.0, and net11.0 when the SDK is 11 or later.
- `ISynergy.Framework.UI.Maui`: .NET MAUI head. Targets `net10.0-android`, `-ios`, `-maccatalyst`, and `-windows10.0.26100.0` on a Windows host (net11.0 equivalents too). The Windows TFM only resolves on Windows.
- `ISynergy.Framework.UI.WinUI`: WinUI 3 head, `net10.0-windows10.0.26100.0` (and net11.0).
- `ISynergy.Framework.UI.WPF`: WPF head, `net10.0-windows7.0`, `-windows8.0` and `-windows10.0.26100.0` (and net11.0).
- Blazor: see `isynergy-framework-ui-blazor`.

Also needed: `ISynergy.Framework.Mvvm` (view models, dialog and navigation abstractions). See `isynergy-framework-mvvm`.

## Version

No fixed version. CI versions each publish by build date (`yyyy.1MMdd.1HHmm`). This skill describes the source with the CHANGELOG `Unreleased` entries applied.

Breaking changes in `Unreleased` that affect these heads:

- `ConfigureServices` on the MAUI, WinUI, WPF and Blazor heads is split into a chain. The old generic overload with five or six type arguments is gone. Migration: `ConfigureServices<TApplication, Context, CommonServices, ExceptionHandlerService, SettingsService, Resources>(...)` becomes `ConfigureServices<TApplication, Resources>().UseContext<Context>().UseCommonServices<CommonServices>().UseExceptionHandler<ExceptionHandlerService>().UseSettings<SettingsService>().RegisterTypes(action)`. A head that omits a `Use*` call has no registration for that service and fails when it is resolved. The WinUI and MAUI heads use the same names.
- `ShellOpenPolicy` also blocks more script, installer, disk image, shortcut, macro-enabled Office and web content types (for example `.html`, `.svg`, `.xlsm`, `.iso`, `.py`). Migration: pass the types your app trusts as `allowedExtensions`.
- WPF updates are refused unless `UpdateOptions.ExpectedSha256` or `ExpectedPublisher` is set. Migration: configure one of them, or set `AllowUnverifiedUpdates`.
- `BaseNavigationService.Dispose()` is no longer virtual. Override `Dispose(bool)` and call `base.Dispose(disposing)`.
- MAUI `EnumCollectionExtension.EnumType` is `Type?`. WinUI `EnumCollection` throws `InvalidOperationException` for an unset or non-enum type.
- `IThemeService` treats `Themes.Default` as the operating system's theme on all heads.

## Bootstrapper

Each head has a chain. Call `ConfigureServices` first, then the `Use*` calls, then `RegisterTypes`. `RegisterTypes` runs last, so its callback runs after every framework registration.

MAUI (`MauiAppBuilder`, namespace `ISynergy.Framework.UI.Extensions`, package `ISynergy.Framework.UI.Maui`):

<!-- example: ui.maui-bootstrap -->
```csharp
builder
    .ConfigureServices<ExampleMauiApp, ExampleResources>()
    .UseContext<ExampleContext>()
    .UseCommonServices<ExampleCommonServices>()
    .UseExceptionHandler<ExampleExceptionHandlerService>()
    .UseSettings<ExampleSettingsService>()
    .RegisterTypes(appBuilder =>
    {
        appBuilder.Services.TryAddSingleton<ExampleService>();
    });
```

- The MAUI chain also has `UseMauiAppForCurrentHead<TApplication>()`, `UseFonts(...)`, `UseThemeColors(...)`, `ConfigureSupportedCultures(...)`, and `ConfigureLogging(...)`.
- `RegisterTypes` has an overload that scans assemblies (`RegisterTypes(action, assembly, filter)`). It carries `RequiresUnreferencedCode`. Use the overload without a scan when the app is trimmed or AOT.
- MAUI registers `UseContext` and `UseCommonServices` as singletons.
- On Windows, `ConfigureServices` also applies the shell chrome styling.

WinUI (`IHostApplicationBuilder`, namespace `ISynergy.Framework.UI.Extensions`, package `ISynergy.Framework.UI.WinUI`): the same names with the `IHostApplicationBuilder` receiver. It has `ConfigureActivationHandlers(...)`, `ConfigureSingleInstance()`, `ConfigureSupportedCultures(...)` and `UseThemeColors(...)`. Do not use it for the MAUI head.

<!-- example: ui.winui-bootstrap -->
```csharp
builder
    .ConfigureServices<ExampleWinUIApp, ExampleResources>()
    .UseContext<ExampleContext>()
    .UseCommonServices<ExampleCommonServices>()
    .UseExceptionHandler<ExampleExceptionHandlerService>()
    .UseSettings<ExampleSettingsService>()
    .RegisterTypes(appBuilder =>
    {
        appBuilder.Services.TryAddSingleton<ExampleService>();
    });
```

WPF (`IHostBuilder`, namespace `ISynergy.Framework.UI.Extensions`, package `ISynergy.Framework.UI.WPF`):

- `ConfigureServices<TResource>(IInfoService infoService)`, then `UseContext<TContext>()`, `UseCommonServices<TCommonServices>()`, `UseExceptionHandler<TExceptionHandlerService>()`, `UseSettings<TSettingsService>()`.
- `RegisterTypes(Action<IConfiguration, IHostEnvironment, IServiceCollection>, Assembly, Func<AssemblyName, bool>)`. WPF has only the scanning overload, so a trimmed WPF app must register views and view models explicitly, and the scanning call is the trim warning.
- `AddUpdatesIntegration(IConfiguration)` on `IServiceCollection` binds `UpdateOptions`.

<!-- example: ui.wpf-bootstrap -->
```csharp
hostBuilder
    .ConfigureServices<ExampleResources>(infoService)
    .UseContext<ExampleContext>()
    .UseCommonServices<ExampleCommonServices>()
    .UseExceptionHandler<ExampleExceptionHandlerService>()
    .UseSettings<ExampleSettingsService>()
    .RegisterTypes(
        (IConfiguration configuration, IHostEnvironment environment, IServiceCollection services) =>
        {
            services.TryAddSingleton<ExampleService>();
        },
        mainAssembly,
        assemblyName => assemblyName.Name?.StartsWith("ISynergy.Framework", StringComparison.Ordinal) == true);
```

The head's `Application` class is the entry point. Derive it from the head's `Application` base, which is abstract and declares `InitializeApplicationAsync()`. The MAUI, WinUI and WPF bases call that method themselves; see the head's `Application.cs` for the constructor parameters.

## Configuration

Each option section is read by hand, not with `ConfigurationBinder`. A property added to an options class later is not bound unless the bootstrapper binds it too. Set values in the section of the same name.

- `ApplicationFeatures:CheckForUpdatesInMicrosoftStore` (bool): MAUI and WinUI bind it. WPF and Blazor do not, so the property keeps its default there.
- `ClientApplicationOptions:ClientId`, `:ClientSecret`, `:Endpoint`: bound on MAUI, WPF and Blazor. A value in a settings file shipped with a client-side head ships with the app; keep secrets out of it.
- `UpdateOptions`: bound by WPF's `AddUpdatesIntegration`. `VersionEndpoint` and `DownloadEndpoint` must be absolute `https` URIs; any other scheme is rejected before a request is made. A download that returns a non-success status throws and nothing is launched. An update is launched only when it passes `ExpectedSha256` (hex SHA-256 of the update file) or `ExpectedPublisher` (common name or full subject of the certificate that signed it, checked with the Windows Authenticode trust provider); when both are set both must pass, and a failing download is deleted. With neither configured the update is refused before download, unless `AllowUnverifiedUpdates` is `true`.

```json
{
  "ApplicationFeatures": { "CheckForUpdatesInMicrosoftStore": true },
  "ClientApplicationOptions": { "ClientId": "<client id>", "Endpoint": "https://api.example.com" }
}
```

<!-- example: ui.features -->
```csharp
return new ApplicationFeatures { CheckForUpdatesInMicrosoftStore = true };
```

## Application lifecycle

`IApplicationLifecycleService` (singleton in MAUI, WinUI and WPF) raises `ApplicationUIReady`, `ApplicationInitialized` and `ApplicationLoaded`. The head's `Application` signals them. Each `Signal*` method publishes its event once; later calls do nothing.

<!-- example: ui.lifecycle -->
```csharp
using var lifecycle = new ApplicationLifecycleService(logger);

lifecycle.ApplicationLoaded += (sender, e) => logger.LogInformation("Application loaded");
lifecycle.SignalApplicationLoaded();
```

## Services

These are implemented by the heads or the shared project. Interfaces are in `ISynergy.Framework.Mvvm.Abstractions.Services` unless noted.

- `IDialogService`: the base dialog service is abstract in the shared project. Each head provides the concrete service (`ContentDialog` on WinUI, a window or page on WPF and MAUI).
- `INavigationService`: the base navigation service is abstract. MAUI, WinUI and WPF each provide one. `BaseNavigationService.Dispose` is not virtual (see Version).
- `ITokenStorageService` (`ISynergy.Framework.UI.Abstractions`): `SaveTokensAsync`, `GetAccessTokenAsync`, `GetRefreshTokenAsync`, `GetIdTokenAsync`, `GetTokenExpiryAsync`, `GetEnvironmentAsync`, `ClearTokensAsync`. Where the tokens are kept depends on the head (on Windows, the Windows credential store). On Android each value is encrypted with an AES-256-GCM key in the Android Keystore (non-exportable) before it is written to the app's private preferences; the stored form is prefixed `v1:`. Legacy plaintext entries are migrated to the encrypted form on first read, and values that cannot be decrypted (for example after a restore without the Keystore key) read as absent and are cleared. On iOS and Mac Catalyst the Keychain items use `AfterFirstUnlockThisDeviceOnly`. On other platforms no secure store exists: reads return null, writes are dropped, and a warning is logged once.
- Backup: the Android preference file is in the app's private storage and is backed up by default. Set `android:allowBackup="false"` on the `application` element, or exclude the preference file (named after the product name) with `dataExtractionRules` (Android 12+) or `fullBackupContent` (older versions). Without the Keystore key the backed-up values cannot be decrypted, but the app should not copy them off the device at all.
- `IDownloadFileService.DownloadFileAsync(folder, filename, bytes)`: saves the file through `IFileService` and then opens it with the operating system's default handler. Use it only for content your application trusts. The file name is reduced to its last segment before saving (`..\..\evil.bat` saves as `evil.bat`). A saved file whose extension is on the `ShellOpenPolicy` blocklist (executables, scripts, installers, disk images, shortcuts, macro-enabled Office documents, HTML and SVG, `.dll`, `.jar`, `.reg` and similar) is saved but not opened, and a warning is logged. `WPF FileService.OpenFileAsync` throws `InvalidOperationException` for the same types.
- `ShellOpenPolicy`: the default blocklist applies to every shell open. Set `ShellOpenPolicy.Default` at startup to change it for the app, or pass a policy to `DownloadFileService`. `new ShellOpenPolicy(additionalBlockedExtensions, allowedExtensions)` adds blocked types, and `allowedExtensions` explicitly overrides the blocklist for those extensions only (for example `.msi` for an installer your app trusts). `WPF FileService` exposes the same policy through its `ShellOpenPolicy` property.
- `IThemeService`: `SetTheme(Themes)` persists the choice and applies it; `Themes.Default` follows the operating system. `ThemeChanged` fires on a change.
- `IMigrationService`, `IClipboardService`, `ICameraService`, `IUpdateService`, `IFileService<T>`: implemented by the heads; the signatures are not covered here.

## Behavior that surprises

- MAUI `PreferencesSettingsService` reloads its settings when a user signs in. It runs from an `async void` handler, so a reload failure is logged as an error and not thrown.
- A single-instance WinUI app redirects the second launch's activation and exits; the first instance receives the activation through `ConfigureSingleInstance`.
- `ApplicationFeatures` and `ClientApplicationOptions` are read once at startup. A change needs a restart.
- `SetLocalizationLanguage` sets the process-wide `CultureInfo` defaults, and `LanguageService.Default` is one shared instance. Call it once per process on these heads.

## Scope

This skill covers the bootstrapper, the Application base, the configuration keys and the main services. It is not exhaustive: the view, blade, dialog and navigation base classes, the converters, the controls and the platform helpers are not covered.
