# UI registration source generator (trim-safe replacement for assembly scanning)

**Status:** SHELVED (2026-12-04): the user chose explicit registration instead, see
[`../progress/trim-sample-explicit-registration.md`](../progress/trim-sample-explicit-registration.md)
**Requested by user:** "use the source generator"; "i don't want a separate project for it. it should be contained in the ui
project" (2026-12-04)
**Related:** [`trim-support-winui-maui.md`](trim-support-winui-maui.md)

## Problem

A fully trimmed `Sample.Maui` stays on the splash screen. In the published `Sample.Maui.dll`, `ShellView`,
`ShellViewModel` and most other views and view models have lost their constructors or are gone, because only the
scanning `ConfigureServices` overload refers to them. (Established from assembly metadata; the runtime exception was not
captured.)

## History: this was tried before

`ISynergy.Framework.UI.SourceGenerator` (and two sibling generators) were added in `ba77fe481` and removed on
2026-05-20 by `1c99ece41` ("revert: remove AOT source generators and IsAotCompatible settings"). The commit gives no
reason. Reading the old UI generator, it should not simply be restored:

| Old behaviour | Effect |
|---|---|
| Registered everything with `TryAddTransient` | ignored `[Lifetime]`; runtime registration is singleton / scoped / transient for views and **scoped** for view models |
| Never added views to the view registry | name-based navigation would not resolve them |
| Emitted a "view name" map whose values were **view model** types | wrong map |
| Looked only at classes with a base list | misses MAUI views whose base type comes from XAML |
| Skipped open generics | scanning includes them |

Packaging also needed repeated fixes (`f8396cd38`, `4f5ed5e9d`).

## Design

The generator writes the same calls a developer would write by hand, so runtime behaviour stays in one place:

```csharp
// generated into the consuming project
namespace Sample.Generated;

internal static class GeneratedUIRegistrations
{
    public static IServiceCollection RegisterGeneratedUITypes(this IServiceCollection services)
    {
        services.RegisterViewModel(typeof(global::Sample.ViewModels.ShellViewModel));
        services.RegisterView(typeof(global::Sample.Views.ShellView));
        services.RegisterWindow(typeof(global::Sample.Views.TestExceptionWindow));
        return services;
    }
}

// the app
.ConfigureServices<App, Context, CommonServices, ExceptionHandlerService, SettingsService, Resources>(builder =>
{
    builder.Services.RegisterGeneratedUITypes();
});
```

- Selection rules are the ones in `ReflectionExtensions.ToViewTypes` / `ToWindowTypes` / `ToViewModelTypes`.
- It covers the project itself and referenced assemblies that reference `ISynergy.Framework.Mvvm`, excluding
  `ISynergy.Framework.*` (the no-scan overload already registers those).
- Additive and opt-in. The scanning overload is unchanged, so no public contract breaks.
- A diagnostic reports a type that looks like a view but cannot be registered, instead of dropping it silently.

### Main technical risk: MAUI XAML

Most sample views are declared as `public partial class InfoView` with no base type in code-behind. The base comes from
MAUI's XAML source generator, and **one source generator cannot see another's output**. For these classes the generator
must read the XAML file (`x:Class` plus root element) and resolve the root type. Phase 0 proves this before anything
else is built. Fallback if it fails: require the base type in code-behind and report a diagnostic where it is missing.

## Reused types (AGENTS.md rule 12)

`RegisterView`, `RegisterWindow`, `RegisterViewModel`, the no-scan `ConfigureServices` overloads,
`ViewTypeRegistry`, `LifetimeAttribute`, `GenericConstants`, `SelectionViewCommands` tests' parity pattern
(`FrameworkRegistrationParityTests`), the two trim smoke apps. The old generator's project file is a starting point.

## Where it lives: inside `ISynergy.Framework.UI` (no new project)

Roslyn only loads generators built for `netstandard2.0`, and the UI library targets `net10.0` / `net11.0`. So
`ISynergy.Framework.UI.csproj` gains a third target that builds only the generator:

- `netstandard2.0` compiles **only** `SourceGenerator/**`, with Roslyn packages and none of the project or package
  references; the `net*` targets exclude that folder and are otherwise unchanged.
- The package puts that output under `analyzers/dotnet/cs/`, **not** `lib/netstandard2.0` (apps must never reference it
  as a library). The package count in `ci.yml` stays the same.
- Samples and tests that use project references need the analyzer wired explicitly (a small `.targets` file in the UI
  project), because a project reference only brings the `net*` output.
- Tests go into the existing `tests/ISynergy.Framework.UI.Tests`, which compiles the generator sources directly. No new
  test project.
- New entries in `Directory.Packages.props`: `Microsoft.CodeAnalysis.CSharp`, `Microsoft.CodeAnalysis.Analyzers`.

This is less common than a dedicated generator project and has more ways to go wrong (per-target settings in
`Directory.Build.props`, `IsAotCompatible`, packaging). Phase 0 has to prove it. **If it cannot be made to work cleanly,
I stop and ask; I will not add a separate project on my own.**

## Phases

0. **Spike** (`.ai/tmp/`): (0) the extra `netstandard2.0` target builds, packs into `analyzers/` only, and leaves the
   `net*` outputs unchanged; (a) resolve MAUI XAML-based views from the XAML file; (b) confirm an analyzer shipped in the
   package reaches an app that references only `UI.Maui` / `UI.WinUI` / `UI.WPF`, since NuGet does not pass analyzers
   through dependencies by default. Go / no-go.
1. **Generator and tests**: selection rules, open generics, XAML resolution, referenced assemblies, diagnostics,
   incremental caching.
2. **Parity tests**: for each head, generated registrations equal what scanning produces for the same fixture.
3. **Packaging and CI**: ship inside the existing UI package; verify the packed layout and that no
   `lib/netstandard2.0` appears; extend the package check in `ci.yml` accordingly.
4. **`Sample.Maui`**: use the generated method; replace the reflective `ViewModelBladeView` constructor in
   `DetailsViewModel` with the `JsonSerializerContext` one; publish fully trimmed and run. Further failures hidden behind
   this one are likely and are fixed here. Then `Sample.WinUI`.
5. **Docs**: readme, CHANGELOG, support matrix (scanning overload = no full trimming).

## Out of scope

- Blazor: `.razor` base types have the same cross-generator problem. Separate decision.
- CQRS and AspNetCore.Blazor generators.

## Done when

- Fully trimmed `Sample.Maui` (Windows) gets past the splash screen and every navigation target opens. The click-through
  needs the user, or permission for UI automation.
- Parity tests pass; 0 ILLink warnings from the framework assemblies; existing tests stay green.

## Open for the approver

1. Do you remember why the generators were reverted on 2026-05-20? If the reason still holds, it must be solved here.
2. No council is proposed: the change is additive. It does re-introduce something deliberately removed, so say so if
   you want one.
3. Registration is an explicit call (`RegisterGeneratedUITypes()`), not automatic. Agreed?
