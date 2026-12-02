# Native AOT Readiness — Plan

**Status:** IN PROGRESS
**Started:** 2026-12-01
**Full review:** [`docs/AOT-READINESS-REVIEW.md`](../../docs/AOT-READINESS-REVIEW.md)

## Goal

Make the I-Synergy Framework libraries usable from Native AOT and trimmed applications, and keep them
that way with a CI gate that actually *runs* trimmed output.

## Why this matters

`IsAotCompatible` is a per-project contract. Consumers publishing with `PublishAot` or `PublishTrimmed`
get silent runtime failures when a library reflects over trimmed members. The analyzer catches statically
provable cases only — a trimmed *run* is required for the rest (see "Key finding" below).

## Key finding (do not repeat this mistake)

`DefaultJsonSerializers.Default`/`Web` were analyzer-clean but **crashed at runtime** under trimming:

```
InvalidOperationException: Reflection-based serialization has been disabled for this application.
```

The analyzer said clean; the binary failed. Any library change here must be validated with an actual
trimmed publish + run, not just a warning count.

## Environment constraints

- SDK `11.0.100` (pinned in `global.json`). ILCompiler packages present.
- **Native AOT publish cannot run on this machine**: no MSVC linker (`link.exe`/`cl.exe` absent).
  Trimming works and is the CI gate.
- `MSBUILDDISABLENODEREUSE=1` + `-nodeReuse:false` is mandatory (see `.ai/project/preferences.md`).
- **Do not run a full-solution `-t:Rebuild`** — 47 projects × multiple TFMs spawns ~15 compilers and
  takes many minutes. Use per-project `-t:Rebuild` (2–40 s each) instead.
- SonarLint's OmniSharp (`~/.sonarlint/.../OmniSharp.dll`) holds ~1.5 GB independently of builds.

## Approach

Each library is taken to **0 own diagnostics** (`IL2xxx` + `IL3xxx`), then certified with
`<IsAotCompatible>true</IsAotCompatible>` in its `.csproj`.

Fix preference order (most to least desirable):

1. **Replace with a generic/AOT-safe API** — `Enum.GetValues<TEnum>()`, `Array.CreateInstance<T>`,
   `Marshal.SizeOf<T>()`, source-generated JSON/config binding.
2. **Annotate the contract** — `[DynamicallyAccessedMembers]` on `Type`/generic parameters;
   `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]` on genuinely reflective public APIs,
   ideally paired with an AOT-safe overload (the `PreferencesExtensions` pattern).
3. **`[UnconditionalSuppressMessage]`** — only when reflection provably targets the instance's own
   type or an enum, i.e. the trimmer cannot have removed it. Always with a `Justification`.
4. **Never** suppress merely to silence a warning that represents a real runtime failure.

## Phases

- [x] **Phase 0 — baseline analyzers.** `EnableTrimAnalyzer`/`EnableAotAnalyzer` repo-wide in
      `Directory.Build.props`, behind `EnableAotAnalyzers` (default `true`, opt out with
      `-p:EnableAotAnalyzers=false`).
- [x] **Phase 1 — certify the initially clean libraries** (18).
- [x] **Phase 2 — Core + Mathematics.** Core: 46 → 0, certified. `DefaultJsonSerializers` reshaped to
      `CreateDefault()`/`CreateWeb()` (`[RequiresUnreferencedCode]`/`[RequiresDynamicCode]`) plus
      `WithContext(JsonSerializerContext, bool web)`. **Mathematics still 92 — not started.**
- [x] **Phase 3 — Mvvm, UI, Automations, Physics.** All 0 and certified (Mvvm 30 → 0, UI 4 → 0,
      Automations 4 → 0, Physics 2 → 0).
- [x] **Phase 5 — trim smoke-test gate.** `tests/ISynergy.Framework.TrimSmokeTests` (console app,
      published `PublishTrimmed=true`/`TrimMode=full`, run by CI step "Trim smoke test").
- [ ] **Phase 4 — remaining libraries** (see progress file for counts).
- [ ] **Phase 6 — platform heads** (`UI.Maui`, `UI.WinUI`, `UI.WPF`) — compiled bindings, trim-safe.

## Definition of done (per library)

1. `dotnet build <proj> -c Release -f net10.0 -t:Rebuild -p:IsAotCompatible=true` → **0** `IL2xxx`/`IL3xxx`
   warnings **owned by that project** (filter by path; referenced-project warnings are not yours).
2. `<IsAotCompatible>true</IsAotCompatible>` added to the `.csproj`.
3. Existing tests for that library still pass (`dotnet test tests/<lib>.Tests`).
4. If the library has public API reachable from a trimmed app, add a check to
   `tests/ISynergy.Framework.TrimSmokeTests/Program.cs`.
5. Counts updated in `docs/AOT-READINESS-REVIEW.md` and the progress file.

## Verification commands

```powershell
$env:MSBUILDDISABLENODEREUSE=1

# Own-diagnostic count for one library (the authoritative signal)
dotnet build src\ISynergy.Framework.<Lib>\ISynergy.Framework.<Lib>.csproj `
  -c Release -f net10.0 -nodeReuse:false --nologo -v:q -t:Rebuild 2>&1 |
  Select-String -Pattern 'warning IL\d{4}' |
  Where-Object { $_.Line -match '\\src\\ISynergy\.Framework\.<Lib>\\' } |
  Measure-Object

# Tests
dotnet test tests\ISynergy.Framework.<Lib>.Tests\ISynergy.Framework.<Lib>.Tests.csproj -c Release -nodeReuse:false

# Trim smoke test
dotnet publish tests\ISynergy.Framework.TrimSmokeTests\ISynergy.Framework.TrimSmokeTests.csproj `
  -c Release -r win-x64 -p:PublishTrimmed=true -p:TrimMode=full -p:GeneratePackageOnBuild=false -nodeReuse:false
tests\ISynergy.Framework.TrimSmokeTests\bin\Release\net11.0\win-x64\publish\ISynergy.Framework.TrimSmokeTests.exe
```

## Notes for the next session

- `DefaultJsonSerializers.Web`/`.Default` **no longer exist** — they are `CreateWeb()`/`CreateDefault()`.
  Call sites already updated.
- `WithTypeInfo<T>` was prototyped and **removed**: a `JsonTypeInfo` is bound to its context's options and
  System.Text.Json rejects serving it elsewhere. Do not re-add it.
- Annotating a public API moves warnings to *callers*. This is correct but shifts work downstream — finish
  a library's public surface before certifying its dependents.
- `IObservableValidatedClass.Validate` is deliberately **not** annotated: it reflects over the instance's
  own properties, so a suppression is correct and callers stay clean.
