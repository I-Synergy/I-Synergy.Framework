# Trim support for UI.WinUI and UI.Maui, backed by tests

**Status:** Phase 1 DONE (2026-12-02): no own ILLink warnings and no trim suppressions in the heads and their UI/Mvvm layers. Next: Phase 2 (smoke apps). Scope narrowed by the user, see "Scope update"
**Requested by user:** "winui and maui should have trim support backed by full tests"
**Related:** [`native-aot-readiness.md`](native-aot-readiness.md) (Phase 6 left the heads at 0 analyzer diagnostics but unproven)

## Goal

`ISynergy.Framework.UI.WinUI` and `ISynergy.Framework.UI.Maui` may state that they support trimming **only for the
platforms where an automated test publishes a fully trimmed app and runs it successfully**. The claim, the project
metadata and the documentation must all say exactly the same thing.

## Scope update (2026-12-02, from the user)

"Ignore Android and iOS tests. Will run them on my Mac later." Therefore:

- **Verified by me on this host:** WinUI and MAUI-on-Windows only.
- **Android, iOS, Mac Catalyst:** I do not build, publish or test them. The MAUI smoke app is still written so it can target them, and the user runs it on their Mac. Those platforms stay **unverified** in every claim until the user reports a passing run.
- Decision 2 (Android emulator) is closed: no AVD is created here. Spike **S2 is dropped**. The macOS / emulator CI jobs in Phase 3 are no longer part of this plan unless the user asks for them later.
- Decisions 1, 3 and 4 still stand as written (claim only what is proven; documenting a failed platform as unsupported is acceptable).

## What is already known (verified in this session)

| Fact | Source |
|---|---|
| Both heads **already** declare `<IsTrimmable>true</IsTrimmable>` (since commit `ba77fe481`), with no trimmed-run test behind it | project files |
| **Corrected:** the Phase 6 "0 own diagnostics" was invalid for UI.Maui (MAUI targets turn the trim analyzer off). Real `TrimMode=full` publishes of the samples: **UI.WinUI 2, UI.Maui 114 own ILLink warnings**; Roslyn with the trim analyzer on: UI.Maui 16 | Phase 0 spikes S1 / S3 |
| MAUI docs: trimming is supported on **Android, iOS, Mac Catalyst**; default is `partial` in Release; `full` is selectable | MAUI trimming + runtimes pages (net-maui-10.0) |
| MAUI docs say **nothing** about Windows trimming; the Windows row is "CoreCLR + JIT + ReadyToRun" | same pages |
| Full trimming removes string-path bindings, `LoadFromXaml`, and the `OnPlatform` / `OnIdiom` **markup extensions** (use the `OnPlatform<T>` / `OnIdiom<T>` element forms) | MAUI trimming page |
| Full trimming makes XAML compiled bindings on by default: every binding needs `x:DataType` | MAUI trimming page |
| `UI.Maui` has **33 `{OnPlatform …}` markup-extension uses** in XAML (analyzer cannot see this) | static scan |
| `UI.Maui`: 0 `LoadFromXaml`, 0 string-path `Binding`, every XAML file with bindings has `x:DataType` | static scan |
| WinUI trimming: no official statement found. Community reports: an unpackaged trimmed publish crashed at startup (0xc000027b) until `EnableMsixTooling=true`; other projects ship trimmed. `Sample.WinUI` (lines 92-93 of its csproj) already sets `PublishTrimmed=True` for non-Debug builds, inside the app project only; `Sample.Maui` does the same | web search (community-level), `Sample.WinUI.csproj` |
| Android SDK + emulator tooling is installed, but there is **no AVD and no attached device** | environment check |
| `ios` / `maccatalyst` cannot be built on this Windows host | environment |

## Constraints that shape the plan

- **MSTest cannot run trimmed** (it discovers tests by reflection), so the existing suites (WinUI 184, MAUI-Windows 183,
  Mac) stay JIT unit tests. The trimmed evidence therefore comes from **smoke apps that run the same scenarios**: scenario
  source is shared between the MSTest project (JIT) and the smoke app (trimmed), so every scenario is exercised both ways.
- `TrimMode=full` is required for the evidence: in `partial` mode the framework assemblies are not trimmed at all.
- Heavy builds: always `MSBUILDDISABLENODEREUSE=1 -nodeReuse:false`, one MAUI publish at a time.
- Only claim what is proven. iOS and Mac Catalyst are documented as supported by Microsoft but are **unverified** until a
  macOS CI job passes; they must not appear in the claim before that.

## Types and tests that are reused (AGENTS.md rule 12)

- `tests/ISynergy.Framework.TrimSmokeTests` — pattern and CI step (console app, `PublishTrimmed`, `TrimMode=full`, run the binary, non-zero exit on failure).
- `ICommandProvider` / `SplashScreenViewModel`, `EnumUtility.GetValues`, `ConfigurationBindingExtensions`, `DefaultJsonSerializers`, the typed MAUI bindings — all become scenarios, not re-implemented.
- Existing MSTest projects `UI.WinUI.Tests`, `UI.Maui.Windows.Tests`, `UI.Maui.Mac.Tests` — gain the shared scenarios; nothing is removed.
- `samples/Sample.WinUI`, `samples/Sample.Maui` — used in Phase 0 spikes; not modified.

## Phases

### Phase 0 — spikes (no repository changes; output goes to `.ai/tmp/`)

Purpose: find out whether each platform is *viable at all* before anything is promised. Each spike ends in a go / no-go.

- **S1 WinUI:** publish `Sample.WinUI` Release `win-x64`, self-contained, `TrimMode=full`, `TrimmerSingleWarn=false`; record every ILLink warning in our assemblies; launch it and record whether it starts. Try `EnableMsixTooling=true` if it crashes.
- ~~**S2 MAUI Android**~~ — dropped (user runs Android / iOS / Mac Catalyst on their Mac).
- **S3 MAUI Windows:** same as S1 for `Sample.Maui` on `net10.0-windows10.0.26100.0`. Docs are silent, so this decides whether Windows can be claimed at all.
- **S4 XAML audit:** list and classify the 33 `{OnPlatform …}` uses in `UI.Maui` (and the sample's `OnIdiom`) that full trimming breaks.

Gate: a platform whose spike fails and cannot be fixed with a justified change is **excluded from the claim and documented as unsupported** — it is not forced.

### Phase 1 — make the libraries trim-correct

- Replace the `{OnPlatform …}` markup extensions in `UI.Maui` XAML. **Audited usage (33 sites, 4 files, 4 distinct values):**
  29 are in `ImageBrowser.xaml`; 24 of those are the *same* value (`WinUI=32, Default=50`) on six size properties of four
  buttons, plus `Size WinUI=18/Default=32` ×4 and one multi-line `IsVisible`; the other 4 are window sizes
  (`WinUI=600/Default=400`) and `IsVisible MacCatalyst=True`. All are `double` except two `bool`. No `{OnIdiom}` markup
  extension is used anywhere (`Sample.Maui` already uses the `OnIdiom` element form). Options, in order of preference:
  1. **Shared named resources** — `<OnPlatform x:Key="…" x:TypeArguments="x:Double" Default="50"><On Platform="WinUI" Value="32"/></OnPlatform>`
     referenced with `{StaticResource …}` (≈4 definitions instead of 33 uses; `Sample.Maui/Resources/Styles/Images.xaml`
     already does this for `OnIdiom`). **Must be proven in S4** that a `StaticResource` that resolves to `OnPlatform<double>`
     survives full trimming when assigned to a `double` property.
  2. **Element form per site** — Microsoft's documented replacement (`<OnPlatform x:TypeArguments="…"><On …/></OnPlatform>`),
     already used in `NavigationItem.xaml`; safe but ~5 lines × 33 sites.
  3. **`x:Static` constants from a C# class** (`DeviceInfo.Platform == DevicePlatform.WinUI ? 32 : 50`) — no runtime type
     conversion, unit-testable, no XAML duplication; moves layout constants into code.
  Not recommended: rooting `OnPlatformExtension` with a `TrimmerRootDescriptor` (keeps the reflective conversion and every
  consumer would need the same workaround); feature switches (the docs list none for `OnPlatform`).
- Fix whatever S1–S3 report in our assemblies; any `DynamicDependency` / `TrimmerRootDescriptor` must carry a justification.
- Set the trim analyzer settings explicitly (`IsTrimmable`, `SuppressTrimAnalysisWarnings=false`, `EnableTrimAnalyzer`) so the library is analyzed with the same rules it claims; remove `IsTrimmable` from any head whose spike failed.

### Phase 2 — shared scenarios + smoke apps

Scenarios (each returns pass/fail with a message): DI bootstrap through `ConfigureServices`; navigation and dialog services; view ↔ ViewModel resolution and compiled bindings (`BusyIndicator`, `TabbedView`, `Window` titles); enum converters / `EnumToArray`; localisation lookups; theme and style resources of the library (XAML loaded at run time); `SplashScreenViewModel` commands; JSON preferences round-trip.

- `tests/ISynergy.Framework.UI.WinUI.TrimSmokeTests` (WinUI app; runs the scenarios on launch, writes a result file, exit code 0/1).
- `tests/ISynergy.Framework.UI.Maui.TrimSmokeTests` (MAUI app, same scenarios; Android and Windows heads; result via file / `adb logcat`).
- Shared scenario source linked into `UI.WinUI.Tests` and `UI.Maui.Windows.Tests` so MSTest runs them on the JIT.

### Phase 3 — automation

- Local script (`.ai/scripts/` or `tests/…/run-trim-smoke.ps1`): publish trimmed, run, assert, per platform.
- CI jobs: Windows (WinUI, MAUI-Windows publish + run), Android (publish; run on an emulator in CI with hardware acceleration), macOS (Mac Catalyst publish + run; iOS device build is publish-only). A CI job that has never run green does not count as evidence.
- The publish step treats ILLink warnings from our assemblies as errors.

### Phase 4 — claims and documentation

- Each head's readme gets a support matrix of **verified** platforms only, with the exact `TrimMode` and Windows App SDK / MAUI versions tested.
- Project metadata (`IsTrimmable`) matches the matrix; progress file and review doc updated.

## Definition of done (per head and platform)

1. `dotnet publish -c Release -p:TrimMode=full` produces **0 ILLink warnings from our assemblies**.
2. The smoke app, trimmed with `TrimMode=full`, runs every scenario and exits 0 on the target (locally or in a CI run that is green).
3. The same scenarios pass on the JIT in the MSTest project.
4. Docs, metadata and CI agree; unverified platforms are explicitly listed as unverified.

## Risks and open points

- **WinUI may not be trimmable** with the Windows App SDK version in use (community evidence of startup crashes). Then the honest outcome is "WinUI: not supported", not a weakened test.
- **Android run-test may only be possible in CI** if this host cannot run an emulator.
- **MAUI on Windows is undocumented** for trimming; it is claimed only if S3 and the smoke app pass, and the docs wording will say it is not covered by Microsoft's documentation.
- **iOS / Mac Catalyst cannot be verified from this machine**; they stay unverified until the macOS CI job is green.
- Smoke apps are new test projects with their own package/TFM matrix; they must not be picked up by `dotnet test` in CI (same exclusion as `TrimSmokeTests`).

## Decisions needed before Phase 0

1. **Scope of the claim:** WinUI, MAUI-Android and MAUI-Windows now; iOS / Mac Catalyst only after a macOS CI job passes. (Recommended.)
2. **Android emulator:** may I create an AVD on this machine (large image, needs a hypervisor), or should Android *run* tests be CI-only?
3. **CI:** may I add new jobs (Windows UI, Android emulator, macOS)? They are slower and the macOS one cannot be validated locally.
4. **Failure policy:** if a platform's spike fails and needs an invasive change, is it acceptable to document it as unsupported instead of forcing it?
