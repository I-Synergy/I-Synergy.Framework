# Native AOT Readiness Review

**Scope:** all 47 `src/` libraries (net10.0 + net11.0, plus MAUI/WinUI/WPF platform heads)
**SDK:** 11.0.100 (pinned in `global.json`), ILCompiler 10.0.15
**Method:** every library built in Release with `IsAotCompatible`, `EnableAotAnalyzer`, `EnableTrimAnalyzer` and `IsTrimmable` forced on, then diagnostics classified per project.

---

## 1. Short answer

**Not yet — but nothing is structurally blocked.**

Every one of the 47 libraries **compiles successfully** with the full AOT and trim analyzers enabled. There are no hard blockers, no unsupported language features, and no library that must be excluded from an AOT deployment.

What stands between the current state and a clean `IsAotCompatible=true` is **~330 analyzer diagnostics**, concentrated in a small number of files. The distribution is very uneven:

| Verdict | Libraries | Own diagnostics |
|---|---|---|
| **AOT-clean and certified** | 23 of 44 non-platform | 0 |
| **Trim-only work** (no dynamic code) | CQRS, UI, Physics | 18 / 4 / 2 |
| **Real AOT work** (dynamic code) | Core, Mathematics, EntityFramework, AspNetCore, Mvvm, UI.Blazor, Automations | 44 / 64 / 36 / 26 / 16 / 22 / 4 |

The 18 clean libraries can adopt `IsAotCompatible` today with no code changes:

`Core`, `Mvvm`, `Automations`, `Physics`, `UI`, `AspNetCore.Authentication`, `AspNetCore.Monitoring`,
`AspNetCore.MultiTenancy`, `Documents`, `EventSourcing`, `Financial`, `Geography`, `Globalization`, `IO`,
`KeyVault`, `KeyVault.Azure`, `Mail`, `MessageBus`, `Monitoring`, `OpenTelemetry`, `Printer.Label`,
`Printer.Label.Dymo`, `Storage`.

> **Status update (2026-12-02):** this section is a point-in-time snapshot taken before the work started. The
> remaining-library counts it lists are out of date and some were measured on Debug builds. The current state,
> per-library results and the libraries that are deliberately *not* certified are tracked in
> [`.ai/progress/native-aot-readiness.md`](../.ai/progress/native-aot-readiness.md).

## 2.4 How trim and AOT breakage is verified

Analyzer warnings alone are **not** sufficient — see the `DefaultJsonSerializers` defect in Phase 2, where
the analyzer was clean and the trimmed binary still threw. Four techniques, in increasing fidelity:

| Technique | Catches | Available here |
|---|---|---|
| Analyzer (`IsAotCompatible`) | statically provable reflection/dynamic code | yes |
| **Trimmed publish + run** | members removed by the trimmer, disabled reflection resolver | yes — this is the CI gate |
| Native AOT publish + run | dynamic-code failures at run time | yes on Windows x64 with the MSVC C++ build tools (used for the UI heads, §2.3) |
| ILSpy / `dotnet-trim` diff | types removed but still referenced by name | yes |

The CI gate is `tests/ISynergy.Framework.TrimSmokeTests`: a console app exercising each certified library's
public surface, published with `PublishTrimmed=true` / `TrimMode=full` and executed. Add a check there for
every library that is certified.

The three platform heads (`UI.Maui`, `UI.WinUI`, `UI.WPF`) are excluded from this count because they
do not target plain `net10.0`; they are assessed separately in §2.3.

---

## 2. Where the risk actually is

Diagnostics split into two very different classes. Conflating them is the usual mistake — they need different fixes and carry different risk.

### 2.1 `IL3xxx` — dynamic code (the real AOT blockers)

These break under AOT because the code generates types or code shapes at runtime that a native compiler cannot pre-generate.

| Project | IL3050 | Root cause |
|---|---:|---|
| Mathematics | 60 | `Array.CreateInstance(Type, …)` (24), `Marshal.SizeOf(Type)` (12), `Expression.Lambda` (10), `Enum.GetValues(Type)` (10), `MakeArrayType` (4) |
| Core | 22 | `Enum.GetValues(Type)` (6), `Array.CreateInstance` (4), `Marshal.SizeOf` (2), `JsonStringEnumConverter()` (2), `Type.MakeArrayType` (2), `Expression`/`Activator` paths |
| EntityFramework | 10 | `Expression.Lambda` (6), `dynamic` binder + `Expression.Property` in `ModelBuilderExtensions` |
| AspNetCore | 10 | routing/model-binding reflection |
| Mvvm | 4 | `Enum.GetValues` in converter paths |
| UI.Blazor | 4 | `Enum.GetValues` in converter paths |
| Automations | 2 | — |

**Highest-value fix:** the `Enum.GetValues(Type)` and `Array.CreateInstance(Type, …)` patterns in `ISynergy.Framework.Core` and `ISynergy.Framework.Mathematics` account for roughly half of all AOT warnings across the whole solution, because every downstream library re-emits them. Fixing the generic helpers in Core once removes warnings from many projects at once.

### 2.2 `IL2xxx` — trimming (lower risk, mechanical)

These only mean "the trimmer cannot prove this member survives". Most are fixable with annotations, not redesign.

| Project | IL2xxx | Typical cause |
|---|---:|---|
| EntityFramework | 26 | `Assembly.GetExportedTypes()`, `ApplyConfigurationsFromAssembly`, `Expression.Property(…, string)` |
| Core | 22 | `Type.GetMethod/GetProperty/GetInterfaces`, `Activator.CreateInstance`, `TypeDescriptor` |
| CQRS | 18 | handler discovery by reflection |
| UI.Blazor | 18 | component/type discovery |
| AspNetCore | 16 | endpoint metadata reflection |
| Mvvm | 12 | view/viewmodel resolution |

These are resolved by adding `[DynamicallyAccessedMembers]` to parameters, `[RequiresUnreferencedCode]` on genuinely reflective entry points, or — better — replacing reflection with source-generated or explicit registration.

### 2.3 Platform heads — NOT resolved (corrected 2026-12-02)

An earlier revision of this section said the heads were at "0 own IL diagnostics" and that the original "46 MAUI
diagnostics" was stale. **That was wrong.** The measurement was invalid for `UI.Maui`: MAUI's build targets
(`Microsoft.Maui.Controls.Common.targets`) switch the trim analyzer **off** (`EnableTrimAnalyzer=false`,
`SuppressTrimAnalysisWarnings=true`) unless `TrimMode=full`, `PublishAot=true` or `_MauiDoNotConfigureTrimAnalyzer=true` is
set, so only the AOT analyzer ran. With the trim analyzer enabled, `UI.Maui` has **16 source-level diagnostics**
(11 × `Binding.DoNothing`, `ConfigurationBinder.GetValue`, `LocalizedStringsExtension`, `ResourceUtility`, one `IL2091`).

More importantly, the Roslyn analyzers cannot see what MAUI's XAML compiler injects into the assembly afterwards. A real
`TrimMode=full` publish of `Sample.Maui` (Windows, win-x64) reports **114 ILLink warnings in `ISynergy.Framework.UI.*`
types**: 33 × `OnPlatformExtension` (exactly the 33 `{OnPlatform …}` uses; "not trim safe"), 30 × string-path `Binding`,
24 × `TemplateBindingExtension`, 19 × `XamlTypeResolver` (runtime XAML loading), 4 × `Binding.DoNothing`, plus
`ConfigurationBinder.GetValue`, `UseMauiAppForCurrentHead<T>` (`IL2091`) and `ResourceUtility` (`IL2087`).
`UI.WinUI` has 2 own ILLink warnings (`EventTriggerBehavior` in `Views/*SelectionView.xaml`).

**Update (2026-12-02, Phase 1 of `.ai/plans/trim-support-winui-maui.md`):** those warnings are fixed — a full-trim publish
of both samples on Windows now reports **0 ILLink warnings in our assemblies**, and the 18 older trim suppressions in the
heads, `UI` and `Mvvm` have been replaced by real fixes (the samples themselves still call the assembly-scanning overloads
and are warned for it). This is still not a trim-support claim: no trimmed app has yet exercised the views.

Until then the heads must not be described as trim-supported. Evidence for any trim claim has to come from
a trimmed publish that is run, not from the analyzer. The plan is `.ai/plans/trim-support-winui-maui.md`.

**Update (2026-12-04, Phases 2-4 of the plan, Windows only):** both heads now have a trimmed run that passes.
`tests/ISynergy.Framework.UI.WinUI.TrimSmokeTests` (23 scenarios) and `tests/ISynergy.Framework.UI.Maui.TrimSmokeTests` (39
scenarios) were published with `TrimMode=full`, run, and checked against an untrimmed control that passes the same scenarios.
`scripts/Invoke-TrimSmoke.ps1` does the publish, the warning attribution (own warnings fail, third-party and MAUI-internal
warnings are reported), the trimmed-output proof (the published CoreLib must be the linker's output) and the run. Local results:

| Head | ILLink warnings (ours / other) | Trimmed run | Untrimmed control |
|---|---|---|---|
| WinUI (`net11.0-windows10.0.26100.0`, win-x64) | 0 / 0 | exit 0, 23/23 | exit 0, 23/23 |
| MAUI on Windows (same TFM, win-x64) | 0 / 1 (`IL2070` in MAUI's `MauiItemsView.DragDrop`) | exit 0, 39/39 | exit 0, 39/39 |

What this proves: the Windows heads start and run their scenarios fully trimmed on this machine. What it does not prove:
Android, iOS and Mac Catalyst (unverified; the user runs them on a Mac), net10.0 Windows (not tested), and anything outside the
scenarios. The `trim-smoke` CI job in `.github/workflows/ci.yml` runs the same script on a Windows runner, but **has not yet run
green**, so CI is not evidence yet. The heads' readmes carry the support matrix.

**Update (2026-12-05, Native AOT, Windows x64 only):** both heads were published with `PublishAot=true` (`net11.0`,
`win-x64`, MSVC C++ build tools installed) and the smoke scenarios ran as native binaries:

| Head | Native AOT run | Trimmed run | Notes |
|---|---|---|---|
| WinUI | 30/30 PASS, exit 0 (final code) | 29/29 PASS, exit 0 (before the enum-description change; not re-run) | selection views bind through internal adapters (see the WinUI readme) |
| MAUI (Windows) | 44/44 PASS, exit 0 (final code) | not re-run on the final code (39/39 on 2026-12-04) | one ILC warning, `IL2070` in MAUI's `MauiItemsView.DragDrop` (MAUI-internal) |

The Core changes behind this: the `IL3050` suppressions on `Enum.GetValues(Type)` were removed from `EnumExtensions`,
`EnumerableExtensions`, `EnumUtility` and `BinaryReaderExtensions`, and `GetDescription` / `GetLocalizedDescription` narrowed
their generic `DynamicallyAccessedMembers` to `PublicFields`. No public signature changed. This fixed MAUI's `EnumCollection`
under AOT. The WinUI selection views now bind through internal adapters; this is a breaking change for consumers that bind
their own types (the consumer must make them `partial` and set `AllowUnsafeBlocks`).

**What this does not prove:** Android, iOS and Mac Catalyst (unverified); net10.0 Windows; the trimmed and untrimmed smoke
controls of both heads on the final code (not re-run since the enum-description change); and the `-Aot` mode of `scripts/Invoke-TrimSmoke.ps1`, which has been written but never
run. The heads are **not** marked `IsAotCompatible`.

**Update (2026-12-04, removal of the in-scope suppressions).** Each suppression was either removed with a real fix,
replaced by an honest contract, or kept with the reason and a measured count. Measured with `EnableTrimAnalyzer` and
`EnableAotAnalyzer` on Release builds, and Debug for Mathematics:

| Suppression | Action | Evidence |
|---|---|---|
| Core `EnumExtensions.GetDescription` / `GetLocalizedDescription` `IL2075` | **removed** (council decision, `.ai/plans/enum-description-trim-annotation.md`). The `System.Enum` overloads yield attribute text only for enum types registered with `EnumTypeRegistry.Register<TEnum>()` (Core registers `Themes`); any other enum yields its member name, on JIT as well. `TryGetDescription` / `TryGetLocalizedDescription` added. **[BREAKING]** for `System.Enum` callers that relied on attribute text without registration | Core Release: 0 IL; Core tests pass; WinUI and MAUI Native AOT smoke pass |
| Core `ObservableValidatedClass.ValidateNested` `IL2026` | removed (not needed) | Core Release: 0 IL |
| Core `ObservableValidatedClass.Validate` `IL2075` | **removed** (2026-12-04, `.ai/plans/observable-reflection-trim.md`). `IObservableClass` carries `DynamicallyAccessedMembers(PublicProperties)`, and `Validate` reads the runtime type through an `IObservableClass` parameter. `IsAssignableFrom` replaces `GetInterfaces().Contains`. **[BREAKING]** for model equality (see CHANGELOG) | Core Release with analyzers: 0 warnings; WinUI and MAUI AOT smoke pass nested validation |
| Core `ObservableClassExtensions.GetProperties` `IL2075` | **removed** (2026-12-04). Takes `IObservableClass`; `ObservableClass.Equals` no longer calls it. Property-by-property comparison is the explicit `HasEqualValues` method | Core Release with analyzers: 0 warnings |
| Core `ObservableClass.Equals` / `GetHashCode` (value equality) | **changed** (2026-12-04, user decision "by reference"). Same reference is equal; a different runtime type is never equal; a saved (non-default) `[Identity]` compares by identity; otherwise reference equality. The hash matches (runtime type and identity value, else the reference hash). `SetValue` and `Property` compare observable values by reference, so a different instance with the same identity is stored and reported | Core tests 710/710; WinUI AOT 35/35; MAUI AOT 49/49 |
| Core `BaseCollectionExtensions` `IL2072` | removed; the requirement is an honest `RequiresUnreferencedCode` on the internal helper and on the 4 public `ToDataTable` overloads (**[BREAKING]**, annotation only) | Core Release: 0 IL |
| Core `DefaultJsonSerializers` `IL3050` (`JsonStringEnumConverter`) | **removed** (council decision 2026-12-04, `.ai/plans/core-math-last-suppressions.md`). The converter is added only by `CreateDefault` / `CreateWeb`, which are already `RequiresDynamicCode`. `WithContext` adds none: a context opts in with `UseStringEnumConverter = true` (or a per-enum `JsonStringEnumConverter<TEnum>`). **[BREAKING]**: without the opt-in an enum is a number and a string read throws `JsonException`. The AspNetCore context overloads inherit this | Trim smoke app, Native AOT, 16/16 PASS (opted-in string enum round trip); JIT tests for opted-in and not-opted-in contexts |
| Physics `EnumExtensions.GetSymbol` `IL2075` | removed: `DynamicallyAccessedMembers(All)` on the generic parameter and `typeof(T)`; test added | Physics Release: 0 IL; tests pass. No trimmed run |
| EventSourcing.EntityFramework `EventSourcingDbContext` `IL2026`/`IL3050` | replaced by `RequiresUnreferencedCode` + `RequiresDynamicCode` (EF Core's contract, **[BREAKING]**) | Release: 0 IL |
| EventSourcing.EntityFramework `DefaultEventTypeResolver`, `JsonReflectionEventSerializer` | **removed** (**[BREAKING]**). Reflection now lives only in the annotated scan overload of `AddEventSourcingEntityFramework`, which produces plain maps. The interfaces carry no attributes | Release: 0 IL |
| EventSourcing.Storage `ReflectionAggregateFactory` | **removed** (**[BREAKING]**). `DictionaryAggregateFactory.Register<TAggregate>` is reflection-free. No aggregate assembly scan is provided: instantiating from a `Type` needs `IL2072` suppressed, which is not allowed | Release: 0 IL |
| Mathematics `ElementSize.MarshalSizeOf` `IL3050` | **removed** (council decision 2026-12-04). Sizes come from primitives, `decimal`, `Half` and `RuntimeHelpers.SizeOf(RuntimeTypeHandle)` (public on net10.0 and net11.0). Reference types throw `NotSupportedException`. **[BREAKING]**: struct sizes are managed sizes (a struct with one `bool` is 1, was 4); enum and struct arrays now work under Native AOT. No annotation on public members | Release: 0 IL; `ElementSizeTest` and `GetNumberOfBytesTest`; Native AOT smoke `GetNumberOfBytes` checks PASS |
| Mathematics `NpzDictionary` `OpenEntry` `IL2026`/`IL3050` | **removed** (council decision 2026-12-04). `NpzDictionary<T>` and `NpzDictionary` carry `RequiresUnreferencedCode` and `RequiresDynamicCode` on the class (**[BREAKING]**, use-site warnings). Interfaces, signatures and lazy loading are unchanged. The interface members cannot carry the attributes (`IL3051`), so the class does | Release: 0 IL |
| Mathematics csproj Debug `NoWarn IL2026;IL3050` | removed | Debug and Release: 0 diagnostics |
| UI.WPF `WpfAppBuilderExtensions.ConfigureServices` `IL2026` | replaced by `RequiresUnreferencedCode` (**[BREAKING]**), matching the WinUI scanning overload | WPF Release: 0 IL |
| Sample.WinUI `GlobalSuppressions.Trimming.cs` (2 `IL2026`, XAML-generated `EventTriggerBehavior`) | **removed** (2026-12-04). With both attributes removed, a trimmed `win-x64` `net11.0` publish reports 0 `IL2026` (the 7 remaining warnings are third-party `IL2104` and one `CS1572`). The file keeps only a comment | Trimmed publish of a fresh copy: 0 IL2026 |
| Sample.Blazor `MainLayout.razor.cs` | not a trim or AOT suppression: it is a Sonar `S3881` `SuppressMessage`. Out of scope and unchanged | n/a |

**Results on the final code (2026-12-04):**

| Check | Result |
|---|---|
| Native AOT smoke, WinUI (`net11.0-windows10.0.26100.0`, `win-x64`) | 30/30 PASS, exit 0. Publish warnings: three `CsWinRT1028` on the smoke app's own types; no framework IL warnings |
| Native AOT smoke, MAUI (same TFM) | 44/44 PASS, exit 0. One ILC warning, `IL2070` in MAUI's `MauiItemsView.DragDrop` (MAUI-internal) |
| Core Release build | 0 IL diagnostics |
| Unit tests | Core 682; Mvvm 309 passed, 2 skipped; UI 131; Physics 62; UI.WinUI (arm64) 193 passed, 9 skipped; UI.Maui.Windows 213 passed, 5 skipped; UI.WPF 85 |

Not run on the final code: the trimmed and untrimmed smoke controls of both heads. The `-Aot` mode of
`scripts/Invoke-TrimSmoke.ps1` has never been run; its `-SelfTest` passed earlier, after a test fix, and the script has not
changed since. Not verified: Android, iOS, Mac Catalyst, net10.0.

**Update (2026-12-05, intermittent WinUI Native AOT smoke failure, resolved).** On `c43da655c` many launches of the WinUI
AOT smoke app ended with exit code 0 and no result (16 of 40 in the performance runs, 31 of 40 when reproduced on the same
publish), so the single passing WinUI AOT runs recorded above did not show a reliable app. Cause, in the smoke app: its
scenarios close the only window, the default `DispatcherShutdownMode.OnLastWindowClose` ends the message loop once the
runner yields, and the preference scenarios' storage `await`s then race with the shutdown; a continuation that loses is
thrown from `DispatcherQueueSynchronizationContext.Post` ("Failed to enqueue callback on DispatcherQueue"). With a forced
1 s `await` after the windows closed, the default mode passed 0 of 10 AOT and 0 of 5 trimmed launches; explicit shutdown
passed 10 of 10 and 5 of 5. After the fix, a fresh `win-x64` AOT publish passed 100 of 100 launches (35/35 each). Why the
unforced trimmed build did not fail is only partly shown: in most of its logged launches the storage operations completed
before the runner yielded. The framework libraries were not changed. For applications: one that closes its last window
and still expects `await`ed work to resume on the UI thread has to set `OnExplicitShutdown` or keep a window open.
`scripts/Invoke-TrimSmoke.ps1` now launches each app several times. With that change `-SelfTest` passed, and `-Aot`
passed 10 of 10 launches for both heads (WinUI 35/35, MAUI 49/49; ILC warnings: none of ours, one MAUI `IL2070`). The
default trimmed mode has not been run since the change.

Core and Mathematics carry no suppression any more (council decision, 2026-12-04; see the table above and the Phase 2 status).
The remaining library-level items are the EventSourcing interface members (`IL3051`) and the test-project pragmas, listed in the
suppression table.

**Update (2026-12-05, Phase 1: library compatibility check).** `tests/ISynergy.Framework.AotCompatibility` is a Native AOT
app that references the 39 libraries whose evaluated `IsAotCompatible` is `true` and roots each one with
`TrimmerRootAssembly`, so the publish analyses all of their code. A build target fails when a claiming library is not
referenced or rooted. The 8 libraries without the claim are listed in its readme with the reason. Publish `win-x64`
(`ReleaseNativeAot`, `TrimmerSingleWarn=false`): exit 0, the binary starts and exits 0.

| Origin | IL warnings | Status |
|---|---:|---|
| Our code | 0 | the Physics `IL3050` sites (`EnumExtensions.GetSymbol`) were fixed (`GetField`, `PublicFields`); Physics tests 62/62 |
| ASP.NET Core framework | 157 MVC, 2 SignalR, 2 Components | MVC is reached only through `AddControllerWithDefaultJsonSerialization`, an annotated opt-in |
| `DYMO.Connect.SDK` (Printer.Label.Dymo) | 17 | third-party, reached through the non-annotated `AddDymoPrinterLabelIntegration` |
| `VaultSharp` (KeyVault.OpenBao) | 8 | third-party, reached through the non-annotated `OpenBaoKeyVaultService` |

Claims that do **not** hold for their non-annotated API (left in place at Phase 1; **withdrawn on 2026-12-05**, see the update below):

- `ISynergy.Framework.AspNetCore.Monitoring`: SignalR through `UseMonitorSignalR` / `AddMonitorSignalR`. Options: annotate those
  two methods `RequiresUnreferencedCode` / `RequiresDynamicCode` (the pattern `AddControllerWithDefaultJsonSerialization`, since removed, already
  uses; consumers see the warnings at their call sites, so this is a contract change), or withdraw the claim.
- `ISynergy.Framework.Printer.Label.Dymo`: the DYMO SDK. Options: annotate `AddDymoPrinterLabelIntegration`, or withdraw the claim.
- `ISynergy.Framework.KeyVault.OpenBao`: VaultSharp. Options: annotate `OpenBaoKeyVaultService` or its registration, or withdraw the claim.
- `ISynergy.Framework.UI.Blazor`: `Components.ComponentProperties` reflection via the component base classes (`LocalizedComponentBase`).
  Razor components are not a Native AOT target; withdraw the claim unless the reflection path is replaced.

`ISynergy.Framework.AspNetCore` holds only while the MVC opt-in method is not called. Its claim is therefore conditional. (Superseded 2026-12-05: the MVC opt-in is removed; see the update below.)

Not run: the CI job `aot-compatibility` (not run on GitHub); the completeness check has no negative test yet.

**Update (2026-12-05, claims withdrawn).** `ISynergy.Framework.AspNetCore.Monitoring`, `ISynergy.Framework.Printer.Label.Dymo`, `ISynergy.Framework.KeyVault.OpenBao` and `ISynergy.Framework.UI.Blazor` no longer carry `IsAotCompatible`. This is the withdrawal option listed above, not an annotation. None of the four carries `IsTrimmable`, so none was added or kept. Each follows the convention of the non-claiming libraries (for example `Mail.SendGrid` and `Documents.Syncfusion`): the property is absent and the reason is in the compatibility app's readme. The four are removed from that app's `ProjectReference` and `TrimmerRootAssembly` items. No public API changed; no warning was suppressed.

Publish of the app (`ReleaseNativeAot`, win-x64, new output folder): exit 0; 157 IL warnings, 0 from our code; the binary starts and exits 0. The 157 are all ASP.NET Core MVC (152 `Microsoft.AspNetCore.Mvc`, 5 `Microsoft.Extensions` MVC internals), reached through the annotated `AddControllerWithDefaultJsonSerialization`. None is from SignalR, Components, DYMO or VaultSharp, because those libraries are no longer analysed. The 29 warnings that left (SignalR 2, Components 2, DYMO 17, VaultSharp 8) are not fixes. `ISynergy.Framework.AspNetCore` keeps its claim, which holds only while the MVC opt-in method is not called. No `src/` project references the four libraries; only their own tests and two samples do.

**Update (2026-12-05, MVC opt-in removed).** `AddControllerWithDefaultJsonSerialization` is removed (both overloads), and `samples/Sample.Api` now uses Minimal API endpoints with `ConfigureDefaultJsonSerialization(SampleJsonContext.Default)`, so it no longer references MVC controllers. The publish of `tests/ISynergy.Framework.AotCompatibility` (`ReleaseNativeAot`, win-x64, new output folder) reports **0 IL warnings in total**: 0 from our code and 0 from dependencies. The 157 MVC warnings above are gone, and the `ISynergy.Framework.AspNetCore` caveat (conditional on the MVC opt-in not being called) no longer applies. Exit 0; the binary starts and exits 0. The SignalR, DYMO and VaultSharp libraries are still not analysed, as described in the previous update.

**Decided: the enum description overloads.** Council decision, implemented in `.ai/plans/enum-description-trim-annotation.md`.
The typed `TEnum` overloads keep their contract. The `System.Enum` path no longer needs the `IL2075` suppression: it yields
attribute text only for enum types registered with `EnumTypeRegistry.Register<TEnum>()`, and any other enum yields its member
name. `TryGetDescription` and `TryGetLocalizedDescription` report whether a type is registered.

**Open question:** both heads still carry `<IsTrimmable>true</IsTrimmable>` for all their target frameworks. That metadata is
per assembly and covers the Android, iOS and Mac Catalyst targets too, which are unverified. It has not been changed; it has to
be decided whether the metadata stays (with the matrix stating the verified scope) or is narrowed to Windows.

Three build facts from this work: `-p:PublishTrimmed=true` or `-p:WindowsAppSDKSelfContained=true` must never be passed on the
command line (they break referenced libraries); the script keeps them in the app projects; and a trimmed and an untrimmed publish
must not share an `obj` folder, or the second one produces a broken build.

---

## 3. Recommended path

### Phase 0 — establish the baseline (no behavior change)

Add to `Directory.Build.props`, gated so it can be turned off:

```xml
<PropertyGroup>
  <EnableTrimAnalyzer>true</EnableTrimAnalyzer>
  <EnableAotAnalyzer>true</EnableAotAnalyzer>
</PropertyGroup>
```

Do **not** set `IsAotCompatible` globally yet — it turns warnings into a build contract per project. Baseline first, then ratchet.

### Phase 1 — adopt `IsAotCompatible` on the 18 clean libraries

Set `<IsAotCompatible>true</IsAotCompatible>` on the libraries with 0 own diagnostics. This is free and immediately documents their guarantee to consumers. It also removes them from the "unknown" set, so any *new* reflection added there fails the build.

### Phase 2 — Core and Mathematics (highest leverage)

**Status (2026-12-04, final): `ISynergy.Framework.Core` and `ISynergy.Framework.Mathematics` are `IsAotCompatible` again.**
The council decision in `.ai/plans/core-math-last-suppressions.md` removed the last suppressions (`DefaultJsonSerializers` IL3050,
`ElementSize` IL3050, `NpzDictionary.OpenEntry` IL2026/IL3050). The earlier withdrawal (same day) is superseded.

Evidence, on the final code:
- Release `--no-incremental` rebuild of Core and Mathematics: 0 warnings, 0 IL diagnostics, no IL suppression of any form left in either library.
- Release builds of Mvvm, AspNetCore and Globalization (dependents of Core): 0 warnings.
- Tests (Debug, JIT): Core 716/716, Mathematics 977 passed / 1 skipped, AspNetCore 19/19.
- Native AOT: the Core trim smoke app (`tests/ISynergy.Framework.TrimSmokeTests`) published with `PublishAot=true`, win-x64, run from an empty folder: 16/16 checks PASS, exit 0. It covers the opted-in string enum round trip and `GetNumberOfBytes` on primitive, enum and struct arrays. Run twice, before and after the `IsAotCompatible` claim was restored.

Breaking changes behind this (see the CHANGELOG): `WithContext` writes enums as numbers unless the context opts in; struct element sizes are managed sizes (a struct with one `bool` is 1 byte); reference-type elements throw `NotSupportedException`; `NpzDictionary` carries `RequiresUnreferencedCode` / `RequiresDynamicCode` on the class.

Dependents that still declare `IsAotCompatible` are unchanged. Their claims rest on Core and Mathematics, which now carry no suppression.

**Earlier status (2026-12-02, superseded): Core complete — 46 → 0 own diagnostics, certified `IsAotCompatible`.** The 0 was reached with suppressions in
place (the `ObservableValidatedClass.Validate` and `ObservableClassExtensions.GetProperties` `IL2075`, the `DefaultJsonSerializers` `IL3050`, and others listed in §2.3).
It is not a claim that Core has no dynamic-code suppressions.

Applied so far in `ISynergy.Framework.Core`:

| Fix | Sites | Approach |
|---|---|---|
| `Enum.GetValues(Type)` | `EnumUtility`, `EnumerableExtensions` (×2), `EnumExtensions` | Private `ValuesOf(Type)` helper with `[UnconditionalSuppressMessage]` — the type is an enum, so no runtime type factory is needed |
| `JsonStringEnumConverter()` | `DefaultJsonSerializers` (×2) | Single `CreateEnumConverter()` factory with `[UnconditionalSuppressMessage]`; enum types are part of the app's type graph |
| `Array.CreateInstance(Type, …)` | `CollectionExtensions.ToArray`, `BinaryReaderExtensions.ReadMatrix` | `[RequiresDynamicCode]` + `[RequiresUnreferencedCode]` on the public API — genuinely runtime-typed |
| `Marshal.SizeOf(Type)` | `BinaryReaderExtensions.ReadMatrix` | Covered by the same annotation |
| `Type.MakeArrayType` | `TypeExtensions.MakeArrayType` | `[RequiresDynamicCode]` |
| `Activator.CreateInstance` | `TypeActivator.CreateInstance<T>`, `TypeExtensions.GetDefaultValue` | Corrected `[DynamicallyAccessedMembers]` to `PublicConstructors` |

Later fixes to reach zero:

| Fix | Sites | Approach |
|---|---|---|
| Reflection over members | `ObjectExtensions.HasMethod/HasProperty`, `CompareUtility.CompareObject`, `ObservableValidatedClass.Validate` | `[RequiresUnreferencedCode]` on the public API and the `IObservableValidatedClass` interface member; internal call sites (`Revert`, `MarkAsClean`) suppressed |
| `DataColumnCollection.Add` | `BaseCollectionExtensions` | `PublicFields` added to the `DynamicallyAccessedMembers` contract on every `ToDataTable` overload |
| `Activator.CreateInstance` | `DataReaderExtensions.MapToList<T>` | `PublicParameterlessConstructor` corrected to `PublicConstructors` |
| `To<T>` / `FindConversionMethod` | `ObjectExtensions` | `[RequiresUnreferencedCode]`; `T` is compile-time so the generic entry point stays usable |

All 656 `Core.Tests` pass after these changes, and the full solution builds with 0 errors.

### `DefaultJsonSerializers` — a real runtime defect, not just a warning

The analyzer-clean version still **failed at run time** under trimming:

```
InvalidOperationException: Reflection-based serialization has been disabled for this application.
```

`Default`/`Web` carried no `TypeInfoResolver`, so the reflection resolver was used — which trimming disables.
The API was reshaped to match the pattern `PreferencesExtensions` already used:

| Member | Contract |
|---|---|
| `CreateDefault()` / `CreateWeb()` | `[RequiresUnreferencedCode]` + `[RequiresDynamicCode]` — JIT only |
| `WithContext(JsonSerializerContext, bool web)` | trim- and AOT-safe; applies the same settings with a source-generated resolver. Enums are strings only when the context sets `UseStringEnumConverter = true` (2026-12-04, **[BREAKING]**) |

`WithTypeInfo<T>` was prototyped and **removed**: a `JsonTypeInfo` is bound to the options of the context
that produced it, and System.Text.Json rejects serving it through any other instance, so the API could not
honour its own contract.

Call sites updated: `JsonSerializerExtensions`, `ResultExtensions`, `SubscriberServiceBus`, `PreferencesExtensions`, `Sample.Blazor`.

**Important:** annotating a public API with `[RequiresDynamicCode]` moves the warning to its callers rather than removing it. `Mathematics` therefore went 64 → 70 as the new contracts propagated to its call sites. This is the correct behaviour — the contract is now explicit — but it means Phase 2 must finish Core's public surface before Mathematics can be certified.

Remaining Mathematics work: replace `Array.CreateInstance(Type, …)`, `Marshal.SizeOf(Type)` and `Expression.Lambda` with generic equivalents (`Array.CreateInstance<T>`, `Marshal.SizeOf<T>`, explicit expression trees) at the ~60 call sites rather than suppressing them.

This phase removes warnings from Core, Mathematics **and** every library that references them.

### Phase 3 — EntityFramework — resolved (2026-12-02)

The original plan was "trim-safe, not AOT-safe". That middle tier does not exist: EF Core's own `DbContext`
constructor is annotated for **both** trimming (`IL2026`, "EF Core isn't fully compatible with trimming") and Native
AOT (`IL3050`). The decision is therefore that the EF-backed libraries — `EntityFramework`,
`EventSourcing.EntityFramework` and `EventSourcing.Storage` — follow EF Core's own contract and are **not certified**
`IsAotCompatible`.

What was done: the helpers that build the model at run time (`ApplyVersioning`, `ApplyTenantFilters`,
`ApplySoftDeleteFilters`, `CombineQueryFilters`, both `ApplyModelBuilderConfigurations` overloads) carry
`RequiresUnreferencedCode` / `RequiresDynamicCode`, and every `AddEventSourcingEntityFramework` overload surfaces the
same contract, so the warning appears at the caller (EntityFramework 18 → 0 own diagnostics, EventSourcing.EntityFramework
2 → 0).

**EventSourcing reflection removed (2026-12-05, council decision).** Interface members are not annotated. The reflection
types are gone; the scan overload of `AddEventSourcingEntityFramework` is annotated and produces plain maps. The
EntityFramework and Storage libraries build with 0 IL in Release, so no suppression remains in them. Neither is
`IsAotCompatible`: both follow EF Core's contract (EventSourcing.Storage references EventSourcing.EntityFramework and
`EventSourcingDbContext`). The three readmes tell consumers to publish with ReadyToRun or plain JIT and **without trimming** — the earlier
advice "trimming + ReadyToRun" was wrong, because EF Core does not support trimming either. The `dynamic` call and the
expression-tree filters were deliberately not redesigned: EF Core is the blocker either way.

### Phase 4 — MAUI head

Convert the remaining string-based bindings to compiled bindings. This aligns with the existing MAUI rules in the repo and is the single change that most improves real-device AOT/trim behavior.

### Phase 5 — verify

**Status: implemented.** `tests/ISynergy.Framework.TrimSmokeTests` is a console app that exercises the
certified libraries' public surface and exits non-zero on any failure. CI publishes it with
`PublishTrimmed=true` / `TrimMode=full` and runs the binary (step "Trim smoke test").

Why a *run* and not just analyzers: the analyzer was clean on `DefaultJsonSerializers`, yet the trimmed
binary threw `InvalidOperationException: Reflection-based serialization has been disabled` on the first
serialize call. Only executing the trimmed output catches that class of failure.

A Native AOT smoke test would catch dynamic-code failures too, but needs the MSVC C++ toolchain on the
runner (see §5).

---

## 4. What is realistic per library

| Library | Target | Effort |
|---|---|---|
| 18 clean libraries | `IsAotCompatible=true` | none |
| CQRS, UI, Physics | `IsAotCompatible=true` after annotations | low |
| Mvvm, Automations | `IsAotCompatible=true` after enum/reflection fixes | medium |
| UI.Blazor | claim withdrawn 2026-12-05 (Razor component reflection; see the Phase 1 update in §2.3) | n/a |
| AspNetCore (+ sub-packages; `AspNetCore.Monitoring` claim withdrawn 2026-12-05) | `IsAotCompatible=true` after routing fixes | medium |
| Core, Mathematics | `IsAotCompatible=true` restored 2026-12-04 after the council decision removed all suppressions; Release 0 IL; Native AOT smoke 16/16 | medium |
| EntityFramework | **not certified by design** — annotated, readme documents the EF Core limit (see Phase 3) | done |
| UI.Maui / UI.WinUI | Windows x64 Native AOT smoke passes on the final code (WinUI 30/30, MAUI 44/44); not marked `IsAotCompatible`; Android, iOS, Mac Catalyst unverified (see §2.3) | in progress |
| UI.WPF | **open**; not assessed for AOT in this change | open |

---

## 5. Environment note

**Historical (2026-12-02).** A real Native AOT publish could not complete on this machine: the ILCompiler analysis stage requires the MSVC linker (`link.exe`), and the C++ build tools were not installed. The publish stopped at the linker probe before ILCompiler ran, so no native compile was performed. On 2026-12-05 the C++ build tools were installed and Native AOT publishes of the UI heads ran (§2.3).

This does **not** affect the findings above — the `IL2xxx`/`IL3xxx` diagnostics come from Roslyn analyzers, which are the same checks `IsAotCompatible` enforces, and they ran to completion for every library.

To run the full publish check, install **Visual Studio → Desktop development with C++** (or the standalone MSVC build tools) and:

```
dotnet publish -c Release -r win-x64 -p:PublishAot=true -p:GeneratePackageOnBuild=false
```

The `GeneratePackageOnBuild=false` is required because `Directory.Build.props` enables packaging by default, which Native AOT rejects.

---

## 6. Bottom line

- **Can we use AOT with our libraries?** Not as a blanket guarantee today — but 18 of 44 non-platform libraries already qualify, and the remaining work is concentrated and tractable.
- **Is anything blocking?** No. Every library compiles with the analyzers on; there is no architectural dead end.
- **Best first move:** enable the analyzers at baseline, certify the 18 clean libraries, then fix Core and Mathematics, which together unlock the most downstream warnings.
