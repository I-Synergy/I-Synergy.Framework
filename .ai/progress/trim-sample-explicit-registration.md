# Trim-safe samples: explicit registration

Status: IN PROGRESS
Started: 2026-12-04
Approved by the user: "yes, go ahead with explicit registration". The source generator plan is shelved.
Related: [`trim-support-winui-maui.md`](trim-support-winui-maui.md)

## Steps
- [x] MAUI: `Sample.Maui` uses the no-scan `ConfigureServices` overload with explicit registration (`Extensions/SampleServiceCollectionExtensions.cs`; compiles)
- [x] MAUI: a check that fails when a sample view, window or view model is not registered (`SampleRegistrationParityTests`, passes; a removed `ShellView` fails it by name)
- [x] MAUI: replace the reflective `ViewModelBladeView` constructor in `DetailsViewModel` (clone delegate; the r1 run opened the page without error)
- [x] MAUI: `SettingsService` JSON for `List<string>` and `Themes` goes through `Serialization/SettingsJsonContext.cs` (was IL2026/IL3050 and, when trimmed, a silent reset of settings; r1 log showed the exception)
- [x] MAUI: opt-in diagnostic `Diagnostics/StartupDiagnostics.cs` (env `SAMPLE_DIAGNOSTIC_LOG`): kept, dormant unless the variable is set
- [x] MAUI: full-trim publish; fix further trim failures found in our assemblies and the sample (current code, `.ai/tmp/spikes/maui-trim-r4`, log `maui-trim-r4.log`: 0 own IL warnings in sample XAML/code (the 5 string-path bindings and `OnPlatformExtension` markup were replaced by compiled bindings with `x:DataType` and `OnPlatform<T>` elements), 0 in `src/ISynergy.*`; the remaining IL warnings are WPF/WinForms/WinRT framework code)
- [x] MAUI: trimmed app gets past the splash screen (confirmed by the user or by evidence from the run) (r3, current code: `.ai/tmp/spikes/diag-maui-r3.log` shows shell presented and 9 pages, 0 failures; screenshot `maui-trim-r3-ui/start.png`)
- [x] WinUI: `Sample.WinUI` uses the no-scan overload with `Extensions/SampleServiceCollectionExtensions.cs`; parity test `SampleRegistrationParityTests` (UI.WinUI.Tests) passes (reads the list from the IL of `RegisterSampleTypes`: running sample code in the test host starts the Windows App SDK auto-initializer, which fails there)
- [x] WinUI: full-trim publish (x64, self-contained via `.ai/tmp/spikes/trim-sample-only.props`; 0 own IL warnings; Syncfusion IL2075/IL2091/IL2057/IL2046/IL2072 are third party) and the trimmed app starts and renders the shell (screenshot `.ai/tmp/spikes/winui-trim-x64-r8-ui/start.png`)
- [ ] WinUI: navigation, settings and details click-through. Verified: the opt-in in-app walk (`SAMPLE_DIAGNOSTIC_LOG`, `SAMPLE_DIAGNOSTIC_PAGE_DELAY_MS`) opens all 9 pages and the settings blade, trimmed (`winui-trim-x64-r10`) and untrimmed (`winui-untrimmed-x64-r11`), with screenshots `winui-trim-x64-r10-ui/p01..p12.png`. Not verified: changing theme, accent, language, details edit/save and selection dialogs (the Syncfusion trial dialog blocks clicks, and UIA `FindAll` fails on this window)
- [x] Docs: scanning overload does not support full trimming (`src/ISynergy.Framework.UI/readme.md`, `UI.Maui` and `UI.WinUI` readmes; CHANGELOG `Changed`, no signature change so no `[BREAKING]`)

## Notes

- Cause of the splash-screen hang (assembly metadata): `ShellView`, `ShellViewModel` and most views / view models lost
  their constructors because only the scanning overload referred to them.
- UI automation / screenshots and process listing were denied by the permission classifier on 2026-12-04.
- WinUI startup failures found and fixed in framework code (not trim-specific): `WindowNativeExtensions` P/Invoked `GetWindowLong` without the `W` entry point; `RegisterViewModel` registered `IDialogViewModel` instead of `IShellViewModel` for `ShellViewModel`, so sign-in could not open the shell. Both in CHANGELOG under Unreleased / Fixed.
- WinUI arm64 Debug and arm64 publish exit at startup in this environment (no self-contained runtime or runtime mismatch); x64 self-contained runs. Publish arm64 with `-p:WindowsAppSDKSelfContained=true` fails for the library project; the spike props scope it to the sample.
- `dotnet publish` with a global `-p:PublishTrimmed=true` fails in referenced libraries (IL1020); keep trimming in the sample props.
- **Resolved (2026-12-04): the untrimmed ReadyToRun exit before `Main` (0xE0434352) is stale build output, not our code.**
  Publishing untrimmed into an `obj` folder that held a trimmed publish reuses the trimmed ReadyToRun app assemblies next
  to untrimmed runtime files (reproduced: `Microsoft.WinUI.dll` 3342336 bytes, `System.Linq.dll` 755496). The same
  sources published untrimmed with ReadyToRun from a folder without build output (`WinUI.dll` 15843328) start, open 9
  pages and the settings blade. Use a clean `obj` when switching trim settings. Verified for WinUI only; the MAUI case is
  assumed to be the same. `Sample.WinUI.csproj` sets `PublishTrimmed=True` for Release, which overrides scratch props, so
  an untrimmed control needs `-p:PublishTrimmed=false`. At HEAD (`c938aad53`) the default (trimmed) publish starts and
  shows "Unable to find an entry point named 'GetWindowLong'", so that bug predates this work.
- MAUI restore of the `ISynergy.Framework.UI.Maui` library needs `Microsoft.NETCore.App.Runtime.Mono.*` 10.0.15, which is not available on this machine. `-p:UseMonoRuntime=false` restores (Windows does not use Mono), and the library must be built once for `win-x64` so its `.pri` exists before the sample publish.
- MAUI trimmed r4 log: `ObjectDisposedException` for `MauiControlsViewModel` (first-chance) from `ObservableClass.SetValueCore` via a `TypedBinding` write during page teardown. It also happens untrimmed (`diag-maui-untrimmed-r5.log`), so it is not a trim issue. It is a framework dispose-ordering issue (view model disposed before its two-way bindings detach); the pages still open, so it is reported, not fixed.
- The two empty title-bar boxes in the WinUI screenshots also appear in the untrimmed build (`winui-control-x64-r7-ui/start.png`), so they are not from trimming.
- The Syncfusion trial licence dialog appears at start in both builds and covers the shell.
