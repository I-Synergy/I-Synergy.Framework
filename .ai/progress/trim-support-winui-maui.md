# Trim support for UI.WinUI and UI.Maui, backed by tests

**Status:** IN PROGRESS (Phase 1, Windows only)
**Started:** 2026-12-02
**Plan:** [`.ai/plans/trim-support-winui-maui.md`](../plans/trim-support-winui-maui.md)

## Steps

- [x] Investigate environment and platform support statements (read-only)
- [x] Write plan and present it for approval
- [x] Phase 0 approved by the user; scope narrowed: Android / iOS / Mac Catalyst are run by the user on their Mac, not by me
- [x] Phase 0 — S1 WinUI spike: **GO for startup** (see result below); behavioural coverage still needs the Phase 2 smoke app
- [x] ~~Phase 0 — S2 MAUI Android spike~~ dropped (user, 2026-12-02)
- [x] Phase 0 — S3 MAUI Windows spike: starts trimmed, but **114 own ILLink warnings** (see result below)
- [x] Phase 0 — S4 XAML audit: the trimmer itself confirms the `OnPlatform` problem (33 warnings = 33 uses); causes of the other XAML warnings still to classify in Phase 1
- [x] Phase 0 — go / no-go per platform recorded below
- [ ] Phase 1 — fix every ILLink warning in our assemblies (**fix, never suppress** — user, 2026-12-02)
  - [x] 1a WinUI: replaced `EventTriggerBehavior`/`InvokeCommandAction` in the two selection views with typed event handlers (`SelectionViewCommands`, tested); deleted the stale `Properties/GlobalSuppressions.Trimming.cs`. Full-trim publish: **0 warnings in our assemblies** (total 24 → 20), app still launches
  - [x] 1b MAUI: the 16 Roslyn-visible diagnostics → **0** on net10.0 and net11.0 windows (trim analyzer forced on), no suppressions; MAUI-Windows tests 194 passed / 4 skipped.
        `Binding.DoNothing` → `BindableProperty.UnsetValue` in 11 `ConvertBack`s (probed on MAUI 10.0.130 **and** 11.0.10, string and typed bindings: identical, source untouched);
        `LocalizedStringsExtension` → compiled binding over a per-key `LocalizedStringEntry`; `ResourceUtility` converts an explicit list of types (**narrower**: custom `[TypeConverter]` types now yield default);
        `ConfigurationBinder.GetValue` → indexer; `DynamicallyAccessedMembers` on `UseMauiAppForCurrentHead<TApplication>`
  - [x] 1c MAUI: all 33 `{OnPlatform}` uses → `x:Static` values from the internal `PlatformValues` class (tested). Full-trim publish of `Sample.Maui`: **our warnings 114 → 72** (OnPlatform 33, DoNothing 4, GetValue, ResourceUtility, IL2091, LocalizedStrings gone); MAUI tests 196 passed / 4 skipped. Hypothesis disproved: the 19 `XamlTypeResolver` warnings are **not** caused by `OnPlatform`
  - [x] 1d MAUI: full-trim publish of `Sample.Maui` (win-x64): **our warnings 72 → 0** (all unique ILLink warnings 546 → 404, the rest are BCL / WinUI / WinRT / MAUI / sample); trimmed sample still launches
        - 19 `XamlTypeResolver` = exactly the 19 `{m:GetString}` uses → `[AcceptEmptyServiceProvider]` on the three markup extensions
        - 24 `{TemplateBinding}`: the XAML source generator emits **every** `TemplatedParent` binding as a string-path `Binding`, even with `x:DataType` (verified in generated code) → new internal `TemplatedParentSizedBorder` declares typed bindings in code (tested: initial value and later changes, same as the string form)
        - 5 others: selection item templates `x:DataType="{x:Null}"` → `x:Object` + `{Binding .}`; `ErrorPresenter` template typed as `KeyValuePair(x:String,x:String)`
  - [x] 1d+: `_MauiDoNotConfigureTrimAnalyzer=true` in `UI.Maui.csproj`, so ordinary builds now run the trim analyzer (net10/net11 windows and net11 android compile with 0 IL / XC)
  - [x] 1e: all 18 older suppressions removed (plus the one in `UI.Blazor` `View<T>`); **0 suppressions** left in the heads, `UI`, `Mvvm`, `UI.Blazor`. User: trim-safe overloads are fine
        - `IViewModel` / `IView` / `IWindow` carry `DynamicallyAccessedMembers` → command discovery and related-view-model lookup need no `RequiresUnreferencedCode` (`ObservableClass` already preserved properties for framework-based ViewModels; the interface annotation makes it hold for every implementation and visible to the analyzer)
        - `GetRelatedViewType` = registry only; assembly search is opt-in (`EnableReflectionViewResolution`, called by scanning registration); `RegisterView`/`RegisterWindow` add to the registry
        - `ViewModelCollection` / `BladeView` / `Summary`: reflective-clone ctor annotated; new ctors take a `JsonSerializerContext` or a clone delegate
        - Enum type names: `EnumTypeRegistry` (Core) / the value's own type instead of `Type.GetType`; WinUI `EnumCollection` uses `EnumUtility.GetValues`
        - WinUI + MAUI `ConfigureServices`: new overload without assembly scanning (registers the framework's own views/windows/view models, **parity with scanning pinned by tests**; the Blazor no-scan overload got the same shared list); scanning overload annotated
        - `WindowsAppSdkHostBuilder`: `Build()` annotated (reflective diagnostic events), new `BuildWithoutDiagnostics()`
        - Verified: full-trim publish of both samples on Windows — the only warnings naming ISynergy are in the **samples' own code** calling the annotated overloads; both launch. `TrimSmokeTests` extended with Mvvm checks and passes fully trimmed. Tests: Core 671, Mvvm 309, UI 124, WinUI 192, MAUI-Windows 199, WPF 85
- [ ] Phase 2 — shared scenarios + `UI.WinUI.TrimSmokeTests` + `UI.Maui.TrimSmokeTests`
  - [ ] 2a WinUI: shared scenario source, run on the JIT by `UI.WinUI.Tests`
  - [x] 2a WinUI: `UI.WinUI.TrimSmokeTests` app (result file + exit code)
  - [x] 2a WinUI: full-trim publish with 0 own ILLink warnings, and the trimmed app runs every scenario
  - [ ] 2b MAUI: shared scenarios run on the JIT by `UI.Maui.Windows.Tests` (34 of 38 pass; 4 need the running MAUI app and are reported inconclusive by name; full MAUI-Windows suite 199 passed, 5 skipped incl. the inconclusive run)
  - [x] 2b MAUI: `UI.Maui.TrimSmokeTests` app (Windows head run here; Android / Mac Catalyst / iOS heads for the user's Mac)
  - [x] 2b MAUI: full-trim publish with 0 own ILLink warnings, and the trimmed Windows app runs every scenario
        (2026-12-04, publish run with the user's permission: trimmed 38/38, exit 0; 1 ILLink warning, IL2070 in MAUI's own
        `MauiItemsView.DragDrop`; untrimmed control 38/38; 652 files / 258 MB -> 446 / 157 MB). The "blocked" note below is
        resolved. A control publish after a trimmed one reuses the trimmed `deps.json` in `obj` and dies on `System.Runtime`;
        remove that file (or clean `obj`) first
- [ ] Phase 3 — local script + CI jobs (Windows only per the scope update; Android / macOS jobs dropped)
  - [x] 3a `scripts/Invoke-TrimSmoke.ps1`: trimmed publish, ILLink attribution (ours fails, MAUI / third-party reported), trimmed-output proof (linker output == published CoreLib), run with timeout and exit-code / result checks, untrimmed control. `-SelfTest` and `-AssessLog` added (sample own warning → gate FAIL, MAUI-only → PASS; self-test passes)
  - [x] 3b local run of both heads: WinUI 23/23 trimmed + 23/23 control, 0 ILLink warnings; MAUI 38/38 trimmed + 38/38 control, 1 MAUI-internal IL2070 (not ours); exit 0 (first run 2026-12-04 14:13; final run recorded in the report)
  - [x] 3c CI job `trim-smoke` added to `.github/workflows/ci.yml` (Windows runner, runs the script, uploads `.ai/tmp/trim-smoke/**` on every run). **Not verified: no run has been green** (phase 3 stays open until it is)
- [ ] Phase 4 — support matrix in readmes, metadata, docs (top line stays open: `IsTrimmable` open question, see below)
  - [x] 4a support matrix in `UI.WinUI` and `UI.Maui` readmes (verified scope only, versions read from the resolved packages, CI not green stated, Android/iOS/Mac Catalyst unverified, scanning overload, WinUI App.xaml resources, MAUI IL2070, mixed-publish warning)
  - [x] 4b `docs/AOT-READINESS-REVIEW.md` and `CHANGELOG.md` updated; smoke app readme status row updated
  - [ ] 4c open question: `IsTrimmable` is set for all targets including unverified ones; not changed (decision for the user)

## Notes

- Both heads already carry `<IsTrimmable>true</IsTrimmable>` (commit `ba77fe481`) **without** a trimmed-run test. Until
  Phase 2 passes, that claim is unverified; Phase 1 removes it for any platform whose spike fails.
- MAUI docs: trimming supported on Android / iOS / Mac Catalyst; Windows not stated; WinUI not stated anywhere official.
- `ios` / `maccatalyst` cannot be built on this host.
- **Correction of a correction (2026-12-02):** `Sample.WinUI.csproj` **does** set `PublishTrimmed` (lines 92-93: False for Debug,
  True otherwise). My earlier "it is Sample.Maui, not Sample.WinUI" was wrong — I had read only the first 70 lines of the file.
  Consequence: a scratch props file cannot turn trimming *off* (the project's later assignment wins); only a command-line
  (global) property can. Passing `-p:PublishTrimmed=true` globally still breaks the referenced library (IL1020), so never pass
  it; `Release` already trims the sample.
- **S1 so far:** untrimmed control (global `PublishTrimmed=false`, Windows App SDK **not** bundled) and trimmed build (not bundled)
  both die at startup with `REGDB_E_CLASSNOTREG` in the Windows App Runtime auto-initializer — environment, not trimming.
  With `WindowsAppSDKSelfContained=true` both launches stay alive, **but both builds were trimmed** (CoreLib 9.3 MB), so that
  run proved only "trimmed + bundled runtime starts"; a clean full-trim vs untrimmed comparison is being redone.
- **S1 finding (ours):** the full-trim publish warns IL2026 for `Microsoft.Xaml.Interactivity.EventTriggerBehavior`
  ("This behavior is not trim-safe") in generated XAML type info for `UI.WinUI` `Views/SingleSelectionView.xaml` and
  `Views/MultipleSelectionView.xaml` (`EventName="QuerySubmitted"` / `"DoubleTapped"` + `InvokeCommandAction`). The other
  ~20 warnings are inside Syncfusion's assemblies.

## S1 result — WinUI (`Sample.WinUI`, win-x64, self-contained, Windows App SDK 2.7.0 runtime bundled)

Clean comparison (2026-12-02): untrimmed control vs `TrimMode=full`, both with `WindowsAppSDKSelfContained=true` scoped to the app.

| | Untrimmed control | Full trim |
|---|---|---|
| Files / size | 548 / 343 MB | 342 / 202 MB |
| `System.Private.CoreLib.dll` | 18.2 MB | 9.3 MB |
| `Microsoft.WinUI.dll` | 15.8 MB | 3.3 MB |
| `ISynergy.Framework.UI.WinUI.dll` | 819 KB | 561 KB |
| ILLink warnings | n/a | 24 |
| Launch (25 s) | alive | alive |

What this proves: a fully trimmed WinUI sample that uses `ISynergy.Framework.UI.WinUI` **starts and survives startup**.
What it does **not** prove: that any page, dialog, converter or behavior works after trimming. "Alive after 25 s" is a launch
check only; no view was opened. The `EventTriggerBehavior` views are exactly the kind of thing that would fail later at run time.

Warnings: 24 total — 2 are ours (`EventTriggerBehavior` in `UI.WinUI` `Views/*SelectionView.xaml`), 2 are the same behavior in
the sample's own generated XAML type info, the other 20 are inside Syncfusion's assemblies (third party).

How to build it (all learned the hard way): `PublishTrimmed` is already `True` for non-Debug in `Sample.WinUI.csproj`;
**never** pass `-p:PublishTrimmed=true` or `-p:WindowsAppSDKSelfContained=true` on the command line — both reach the referenced
library projects and break them (`IL1020` / "should not be applied to a class library"). Scope them to the app project (scratch
props via `CustomBeforeMicrosoftCommonProps`), force trimming off with a global `-p:PublishTrimmed=false`, and pass
`-p:IntermediateLinkDir=<fresh dir>` to be sure the linker re-runs. Without the bundled runtime the unpackaged app dies with
`REGDB_E_CLASSNOTREG` (untrimmed too), so that is environment, not trimming.

## S3 result — MAUI on Windows (`Sample.Maui`, `net11.0-windows10.0.26100.0`, win-x64, unpackaged, self-contained)

| | Untrimmed control | Full trim (`TrimMode=full`) |
|---|---|---|
| Files / size | 719 / 553 MB | 499 / 374 MB |
| `System.Private.CoreLib.dll` | 18.2 MB | 10.7 MB |
| `Microsoft.Maui.Controls.dll` | 5.7 MB | 4.1 MB |
| `ISynergy.Framework.UI.Maui.dll` | 901 KB | 672 KB |
| ILLink warnings | n/a | 589 (546 unique) |
| Launch (25 s) | alive | alive |

"Alive after 25 s" is a launch check only. With 114 warnings in our own types, it says nothing about the windows and views
the sample start path does not open.

### Warnings in **our** types (114 unique, `ISynergy.Framework.UI.*` — the MAUI head)

| Count | Trigger | Notes |
|---:|---|---|
| 33 | `OnPlatformExtension` ctor | = the 33 `{OnPlatform …}` uses; trimmer text: "The OnPlatformExtension is not trim safe" |
| 30 | `Binding(String, …)` / `Binding()` | string-path bindings in XAML-generated code (`<>c.<InitializeComponent>`), `Styles/Generic`, `ErrorPresenter`, the selection views/windows, and `LocalizedStringsExtension` |
| 24 | `TemplateBindingExtension` | `{TemplateBinding}` in `Resources/Styles/Generic.xaml` |
| 19 | `XamlTypeResolver` | runtime XAML-loading path in `InitializeComponent` (views, windows, `ImageBrowser`) — may be a consequence of the markup extensions above; to verify after they are replaced |
| 4 | `Binding.DoNothing` | `ConvertBack` of four converters (11 source sites) |
| 1 | `ConfigurationBinder.GetValue` | `Application.InitializeEnvironmentVariables` (same fix as UI.Blazor: use the indexer) |
| 1 | `IL2091` | `UseMauiAppForCurrentHead<TApplication>` needs `DynamicallyAccessedMembers(PublicConstructors)` |
| 2 | `TypeDescriptor.GetConverter` / `IL2087` | `ResourceUtility.ConvertFromString<T>` |

The other ~430 unique warnings belong to the BCL, WinUI (`MS.*`, `WinRT`), MAUI and the sample app (34), not to us.

### Why the analyzer said 0 (correction of the Phase 6 report)

`Microsoft.Maui.Controls.Common.targets` sets `EnableTrimAnalyzer=false` and `SuppressTrimAnalysisWarnings=true` unless
`TrimMode=full`, `PublishAot=true` or `_MauiDoNotConfigureTrimAnalyzer=true`. The Phase 6 measurement therefore ran no trim
analyzer on `UI.Maui`. With `-p:_MauiDoNotConfigureTrimAnalyzer=true` Roslyn reports **16** source-level diagnostics for
`UI.Maui` (11 `Binding.DoNothing`, `GetValue`, `LocalizedStringsExtension`, `ResourceUtility` ×2, `IL2091`). The XAML-compiler
output (OnPlatform, TemplateBinding, string `Binding`, `XamlTypeResolver`) is invisible to Roslyn and only appears in ILLink.
The original review's "46 MAUI diagnostics" was therefore **not** stale; my statement that it was is withdrawn.

## Phase 0 verdicts

| Platform | Verdict | Reason |
|---|---|---|
| WinUI (Windows) | **GO** | trimmed sample starts; only 2 own warnings (`EventTriggerBehavior`, fixable); needs the smoke app to prove behavior |
| MAUI on Windows | **GO, large Phase 1** | trimmed sample starts, but 114 own warnings (≈100 from XAML constructs) must be fixed before any claim; Microsoft's docs do not cover Windows trimming |
| MAUI Android / iOS / Mac Catalyst | **not assessed by me** | user runs these on their Mac; the XAML fixes are platform-independent and apply there too |

## Method notes (so the next person does not repeat the detours)

- Measure trim readiness with a **real `TrimMode=full` publish**, not with the analyzers alone. For MAUI also pass
  `-p:_MauiDoNotConfigureTrimAnalyzer=true` if you want Roslyn's view.
- App-scoped properties go through a scratch props file (`CustomBeforeMicrosoftCommonProps`, conditioned on
  `$(MSBuildProjectName)`), never as global properties: `PublishTrimmed=true` → `IL1020` in referenced libraries;
  `WindowsAppSDKSelfContained=true` → "should not be applied to a class library". `PublishTrimmed=false` as a global is fine.
- Force the linker to re-run with a fresh `-p:IntermediateLinkDir=<dir>`; compare file sizes against the control, because a
  silently untrimmed "trimmed" build looks fine.
- Scratch props files and publish outputs live in `.ai/tmp/spikes/` (git-ignored).
- **2b MAUI blocked (2026-12-03):** the permission system denied the Bash command that runs the trimmed Windows
  publish of `ISynergy.Framework.UI.Maui.TrimSmokeTests` (the command included an `rm -rf` of the link folder). Not retried
  in another form. Still open: trimmed publish + run, control publish, ILLink warning count, the Android / iOS / Mac
  Catalyst build checks (unverified, user runs them on a Mac). `ISynergy.Framework.UI.Maui.TrimSmokeTests` builds (Windows Debug).
- 2b MAUI: a `python3` heredoc started by a shell command hung and was moved to the background; killing it was denied.
  The process is still running; it is harmless to the build but should be stopped by the user.
