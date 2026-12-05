# Native AOT Readiness

**Status:** IN PROGRESS
**Started:** 2026-12-01
**Plan:** [`.ai/plans/native-aot-readiness.md`](../plans/native-aot-readiness.md)
**Review:** [`docs/AOT-READINESS-REVIEW.md`](../../docs/AOT-READINESS-REVIEW.md)

## Snapshot

| | Count |
|---|---|
| Libraries certified `IsAotCompatible` | **39** |
| Libraries remaining (non-platform) | **0 with own diagnostics** — 5 are analyzer-clean but deliberately not certified (see below) |
| Platform heads (UI.Maui / UI.WinUI / UI.WPF) | **reopened** — earlier "0" was invalid for MAUI (trim analyzer off); see `.ai/progress/trim-support-winui-maui.md` |
| Remaining own diagnostics | **0** |

## Steps

- [x] Phase 0 — enable trim/AOT analyzers repo-wide in `Directory.Build.props`
- [x] Phase 1 — certify the 18 initially clean libraries
- [x] Phase 2a — Core: 46 → 0, certified
- [x] Phase 2b — `DefaultJsonSerializers` reshaped (real runtime defect found by trimmed run)
- [x] Phase 3 — Mvvm (30 → 0), UI (4 → 0), Automations (4 → 0), Physics (2 → 0), all certified
- [x] Phase 5 — trim smoke-test console app + CI step
- [x] Phase 2c — Mathematics: 92 → 0, certified. Generic code made reflection-free (`Constants.One/Zero<T>`, new internal `ElementSize.Of(Type)`); the type-erased `Array`/`Type` tensor layer + MAT/NPY/NPZ readers carry `RequiresDynamicCode`/`RequiresUnreferencedCode` (~190 lines, 15 files, all in `Matrices/` tensor files and `IO/`); `NpzDictionary<T>` keeps the contract on its ctor/creators and suppresses in `OpenEntry` (interface members cannot carry the attributes)
- [x] Phase 4a — CQRS: 18 → 0, certified (private helpers in `ServiceCollectionExtensions` got `RequiresUnreferencedCode`; public entry points were already annotated; no new public surface)
- [x] Phase 4b — EntityFramework: 36 (Debug) / 18 (Release) → 0 own diagnostics by annotation; **not certified by design** (EF Core is neither trim nor AOT compatible)
- [x] Phase 4c — AspNetCore: 42 → 0, certified. JSON reshaped additively: reflection overloads kept + annotated, new `JsonTypeInfo<T>` / `JsonSerializerContext` siblings (`ToResult`, `ToPaginatedResult`, `ReadAsAsync`, `ApplyDefaultJsonSerializerOptions`, `ConfigureDefaultJsonSerialization`); `GlobalExceptionHandler` uses an internal source-generated `ProblemDetailsJsonContext`; `AddControllerWithDefaultJsonSerialization` + object-attribute HTML helpers annotated only (MVC / reflection by nature)
- [x] Phase 4d — UI.Blazor: 22 → 0, certified. Options bound manually (MAUI precedent); `Application` reads `_configuration[nameof(Environment)]`; `[DynamicallyAccessedMembers(PublicConstructors)]` on the four service generics; `ConfigureServices` split: new trim-safe overload **without** assembly scanning, scanning overload kept + `RequiresUnreferencedCode`; `View<T>` reflection fallback suppressed (ICommandProvider is the trim-safe path)
- [x] Phase 4e — wrapper packages: all own diagnostics resolved except the 2 EF-inherent ones in EventSourcing.EntityFramework. Four libraries are at 0 but deliberately **not** certified (see below)
- [ ] Phase 6 — platform heads: **reopened 2026-12-02**. The earlier "0 own diagnostics" was invalid for UI.Maui (MAUI targets disable the trim analyzer); a real `TrimMode=full` publish finds 114 own ILLink warnings (MAUI) and 2 (WinUI). Tracked in `.ai/progress/trim-support-winui-maui.md`

## Certified (39) — `IsAotCompatible=true`, 0 own diagnostics

`Core`, `Mathematics`, `MessageBus.Azure`, `MessageBus.RabbitMQ`, `EventSourcing.Storage.Azure`, `EventSourcing.Storage.S3`, `OpenTelemetry.Sentry`, `AspNetCore.Globalization`, `KeyVault.OpenBao`, `Mail.Microsoft365`, `Monitoring.Client`, `OpenTelemetry.ApplicationInsights`, `Storage.Azure`, `Storage.S3`, `CQRS`, `AspNetCore`, `UI.Blazor`, `Mvvm`, `UI`, `Automations`, `Physics`, `AspNetCore.Authentication`, `AspNetCore.Monitoring`,
`AspNetCore.MultiTenancy`, `Documents`, `EventSourcing`, `Financial`, `Geography`, `Globalization`, `IO`,
`KeyVault`, `KeyVault.Azure`, `Mail`, `MessageBus`, `Monitoring`, `OpenTelemetry`, `Printer.Label`,
`Printer.Label.Dymo`, `Storage`

## Not certified — analyzer-clean (0 own diagnostics), held back on purpose

`IsAotCompatible` also promises that the dependencies work trimmed/AOT. A clean analyzer run on our own code does not
prove that, so these stay uncertified:

| Library | Own diagnostics | Why it is not certified |
|---|---:|---|
| Mail.SendGrid | 0 | SendGrid SDK depends on **Newtonsoft.Json** (reflection serializer, not trim-safe). Was certified earlier this session and **reverted**. |
| Documents.Syncfusion | 0 | Syncfusion SDK is not AOT-compatible; the library's own docs already say `PublishAot` apps cannot use it. |
| EntityFramework | 0 (was 18 in Release) | EF Core is not trim or AOT compatible (its `DbContext` ctor warns for both). Decision 2026-12-02: follow EF's contract; runtime model-building helpers annotated; readme says ReadyToRun/JIT, no trimming. |
| EventSourcing.EntityFramework | 0 (was 2) | Same. Both `AddEventSourcingEntityFramework` overloads annotated; `EventSourcingDbContext` ctor suppressed with that justification. |
| EventSourcing.Storage | 0 | Built on EF Core via EventSourcing.EntityFramework; same contract (readme section added). |

Resolved in this phase: `EventArchiver` now takes an `IAggregateFactory` (`ReflectionAggregateFactory` keeps the old
assembly-scan behaviour, `DictionaryAggregateFactory` is reflection-free; `AddEventArchiving(configuration, factories)`
is the trim-safe registration). `IDocumentService.GenerateExcelSheetAsync<T>` / `DocumentService` annotate `T` with
`DynamicallyAccessedMembers(PublicProperties | PublicFields)`.

**Unverified vendor SDKs in certified wrappers:** the other certified wrappers (Azure.*, AWSSDK, RabbitMQ.Client,
VaultSharp, Graph/Azure.Identity, OpenTelemetry exporters) were certified on own-code diagnostics; I did not verify
each SDK's trim/AOT status. The `TrimSmokeTests` app only covers what it references — extend it before relying on
these in a trimmed publish.

## Platform heads — CORRECTED 2026-12-02

The table that was here ("0 own diagnostics" on every TFM) is **invalid for UI.Maui**: MAUI's build targets set
`EnableTrimAnalyzer=false` / `SuppressTrimAnalysisWarnings=true` unless `TrimMode=full`, `PublishAot=true` or
`_MauiDoNotConfigureTrimAnalyzer=true`, so only the AOT analyzer ran. Measured properly:

| Head | Roslyn trim+AOT analyzers, enabled | Real `TrimMode=full` publish (ILLink), warnings in our types |
|---|---:|---:|
| UI.WinUI | 0 | 2 (`EventTriggerBehavior`) |
| UI.Maui | 16 | 114 (33 `OnPlatform`, 30 `Binding`, 24 `TemplateBinding`, 19 `XamlTypeResolver`, 4 `Binding.DoNothing`, 4 other) |

The Roslyn analyzers cannot see IL injected by MAUI's XAML compiler, so a trimmed publish is the only reliable measure for
the heads. The original review's "46 MAUI diagnostics" was therefore not stale. Fixes already made in Phase 6
(`EnumUtility.GetValues`, `SplashScreenViewModel`, six typed bindings) remain valid but do not make the heads trim-clean.
**Update:** Phase 1 brought the full-trim publish to 0 own ILLink warnings for both heads on Windows; the 18 older suppressions were
replaced by fixes; nothing has exercised the views trimmed yet. Details, results and plan: `.ai/progress/trim-support-winui-maui.md`, `.ai/plans/trim-support-winui-maui.md`.

## Suggested order for the next session

1. ~~Decide the EntityFramework contract~~ — done 2026-12-02 (follow EF Core's contract; not certified; see above).
2. **Decide the vendor-SDK policy** for Mail.SendGrid and Documents.Syncfusion (certify with a documented caveat, or
   leave uncertified); extend `TrimSmokeTests` to cover more certified wrappers.
3. **Decide whether the platform heads should claim trim support** (WinUI / MAUI) and, if so, verify on real targets
   (Android release trimmed build, iOS) — not possible from this machine for iOS/Mac Catalyst.

## Commit state

Everything through Phase 6 was committed in `0aaef550b` (`feat(aot): make 39 libraries trim/AOT compatible and resolve
the platform heads`). The EntityFramework decision (annotations in `EntityFramework` / `EventSourcing.EntityFramework`,
three readme sections, review-doc and progress updates) is **not committed yet**.

## Notes

- **JSON pattern for wrappers (additive, nothing removed):** types that have a reflection and an AOT-safe constructor
  (`MessageBus.*` publishers/subscribers) capture the (de)serializer in a delegate in each constructor; the reflection
  constructors and the public overloads that use them carry `RequiresUnreferencedCode`/`RequiresDynamicCode`. Types
  whose members implement an interface (`JsonReflectionEventSerializer`, `DefaultEventTypeResolver`, `NpzDictionary<T>`)
  annotate the constructor and the registering overload, and suppress inside the members, justified by "the instance
  is only obtainable through the annotated constructor". Fixed-shape payloads get an internal source-generated context
  (`EventArchiveJsonContext` in `EventSourcing.Storage.Azure`/`.S3`, byte-identical output pinned by tests; both
  projects now expose internals to their test project).
- `KeyValuePairJsonConverter<TKey,TValue>` (Sentry) writes/reads primitives, numbers, dates, `Guid`, `JsonElement`
  directly and routes anything else through `options.GetTypeInfo(type)`; the resolver decides (reflection on the JIT,
  a context under AOT). `MessageBus.RabbitMQ` subscriber now builds its `JsonSerializerOptions` once instead of per message.

- **Configuration binding is reflection-free.** `ISynergy.Framework.Core.Extensions.ConfigurationBindingExtensions`
  (new, Core) provides `GetString` / `GetNullableString` / `GetParsable<T>` / `GetNullableParsable<T>` / `GetEnum<T>` /
  `GetStringArray` and `ConfigureFromSection<TOptions>(section, bind, watchChanges)`. Never use `Bind`, `GetValue<T>`
  or `Configure<T>(IConfiguration)` in a certified library. Semantics: absent key keeps the property's current value;
  invalid value throws `InvalidOperationException`; empty value for a non-string type keeps the fallback (Bind would
  throw); **arrays are replaced, not appended** (`Bind` appends to the default — only `Microsoft365MailOptions.Scopes`
  has a non-empty default). `Configure<T>(section)` call sites keep `IOptionsMonitor` reload via `watchChanges: true`;
  `section.Bind` sites do not (as before).
- **Maintenance cost:** each options class is now bound by a hand-written `BindOptions` next to its `AddXxx` method —
  a property added later must be bound there too, or it silently stops being configurable.

- **Measure diagnostics in Release (`-c Release`), not Debug.** Mathematics has 44 `#if DEBUG` self-checks that recompute
  results through the type-erased `Array` API; they inflate the Debug count and, if annotations are propagated
  mechanically in Debug, they drag `Matrix.Product`, the decompositions and `OctaveEnvironment` in (a blind propagation
  script produced 383 attributes and IL2046/IL3051 errors before it was reverted). Release is what is trimmed and
  published. `Mathematics.csproj` therefore sets `NoWarn IL2026;IL3050` for **Debug only**. Other libraries' recorded counts
  may also include Debug-only code — re-measure with `-c Release` before planning work.
- **Behaviour changes in Mathematics (both tested, 965 tests green):** `ElementSize.Of` uses *managed* sizes (bool = 1,
  char = 2) where `Marshal.SizeOf` gave 4 and 1 — correct for `Buffer.BlockCopy`, which counts managed bytes.
  `Constants.One/Zero<T>` no longer go through `To<T>`: known numeric types + `Complex`, then `IConvertible` via
  `Convert.ChangeType`; any other `T` now throws `NotSupportedException` instead of using an `op_Implicit(int)`.
- Only `ISynergy.Framework.Mathematics.Tests` references Mathematics, so the new annotations cascade nowhere else.

- **UI.Blazor has no unit tests** (only the `Sample.Blazor.UI.Tests` Playwright suite): the manual options binding and the
  no-scan `ConfigureServices` overload are verified by build only. Any property added to `ClientApplicationOptions` /
  `AnalyticOptions` must now also be bound in `AddFrameworkServices`.
- Sample.Blazor calls the scanning overload, so it shows IL2026 there (expected); a trimmed Blazor app should use the
  no-scan overload and register views/view models explicitly.

- **Pre-existing bug (not fixed, Core public contract):** `Result<T>.Data` is get-only and `Result<T>` has a public
  parameterless ctor, so System.Text.Json never populates `Data` on deserialize — on the reflection path *and* the
  source-generated path. `ToResult<T>()` therefore returns a result with `Data == default`. Fix needs
  `[JsonConstructor]` on `Result(T data)` (+ `Succeeded`/`Messages` settable or ctor params) — decide separately.
- `GlobalExceptionHandler` now ignores the app's configured `Microsoft.AspNetCore.Http.Json.JsonOptions` for the
  problem-details body (fixed source-generated metadata; `ProblemDetails` carries explicit property names).
- Sample.Api now shows IL2026/IL3050 at `AddControllerWithDefaultJsonSerialization` — expected, MVC is not trim-safe.

- `DefaultJsonSerializers.Web`/`.Default` are now `CreateWeb()`/`CreateDefault()`. Call sites updated
  (`JsonSerializerExtensions`, `ResultExtensions`, `SubscriberServiceBus`, `PreferencesExtensions`,
  `Sample.Blazor`).
- `WithTypeInfo<T>` was prototyped and removed — do not re-add.
- `IObservableValidatedClass.Validate` is intentionally unannotated (suppression inside the implementation).
- Annotating a public API pushes warnings to callers; finish a library's surface before certifying dependents.
- Do **not** run a full-solution `-t:Rebuild`; it spawns ~15 compilers and takes many minutes.
