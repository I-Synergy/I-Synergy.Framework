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
| Native AOT publish + run | dynamic-code failures at run time | no (needs MSVC linker) |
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

### 2.3 Platform heads — resolved

The original review counted 46 own diagnostics in `ISynergy.Framework.UI.Maui`, attributed to string-based XAML
bindings. Re-measured in Release on every TFM that builds on Windows, all three heads are at **0 own IL diagnostics**
(`UI.WPF`: `net10.0-windows7.0` / `windows10.0.26100.0` and `net11.0-windows10.0.26100.0`; `UI.WinUI`: `net10.0` and
`net11.0` `windows10.0.26100.0`; `UI.Maui`: `net10.0`/`net11.0` `android` and `windows10.0.26100.0`). `ios` and
`maccatalyst` TFMs cannot be built on Windows and were **not measured**.

What was actually fixed: `Enum.GetValues(Type)` in the enum converters / markup (new `EnumUtility.GetValues(Type)` in
Core), and `SplashScreenViewModel` no longer enumerates its commands by reflection (it implements `ICommandProvider`).
The remaining string-path `new Binding(nameof(...))` calls in `BusyIndicator`, `TabbedView` and `Window` were converted
to the typed `SetBinding(property, static (TSource s) => s.Prop)` form; MAUI's binding source generator intercepts all six
call sites, so they no longer resolve properties by reflection at run time. The analyzer did **not** flag the string-path
form on MAUI 10/11, so a clean analyzer run alone would have hidden that hazard.

The heads are **not** marked `IsAotCompatible`: WPF cannot be trimmed at all, and trimming/NativeAOT support for MAUI on
Windows and for WinUI is a platform-support question, not something this analyzer pass can establish.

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

**Status: Core complete — 46 → 0 own diagnostics, certified `IsAotCompatible`.**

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
| `WithContext(JsonSerializerContext, bool web)` | trim- and AOT-safe; applies the same settings with a source-generated resolver |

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
`RequiresUnreferencedCode` / `RequiresDynamicCode`, and both `AddEventSourcingEntityFramework` overloads surface the
same contract, so the warning appears at the caller (EntityFramework 18 → 0 own diagnostics, EventSourcing.EntityFramework
2 → 0). The three readmes tell consumers to publish with ReadyToRun or plain JIT and **without trimming** — the earlier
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
| Mvvm, UI.Blazor, Automations | `IsAotCompatible=true` after enum/reflection fixes | medium |
| AspNetCore (+ sub-packages) | `IsAotCompatible=true` after routing fixes | medium |
| Core, Mathematics | `IsAotCompatible=true` after generics refactor | medium-high |
| EntityFramework | **not certified by design** — annotated, readme documents the EF Core limit (see Phase 3) | done |
| UI.Maui / UI.WinUI / UI.WPF | 0 own diagnostics on every TFM buildable on Windows; not marked `IsAotCompatible` (see §2.3) | done |

---

## 5. Environment note

A real Native AOT publish could not complete on this machine: the ILCompiler analysis stage requires the MSVC linker (`link.exe`), and the C++ build tools are not installed. The publish stops at the linker probe before ILCompiler runs, so no native compile was performed.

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
