# Remove remaining suppressions (NOSONAR, S2436 pragmas, NoWarn, CA1422) and open follow-ups

User: "pick everything up without asking me". Standing rule: fix at the root, never suppress; public API breaks allowed (CHANGELOG BREAKING, BOM and LF/CRLF kept); delete nothing the user did not ask to remove except dead code listed below.
Reuses existing types only; no new public types except where a redesign needs them (state in the progress notes).

Groups (sequential, one build at a time, MSBUILDDISABLENODEREUSE=1 -nodeReuse:false -maxcpucount:1 -c Release):
1. NOSONAR in Mathematics (47)
2. NOSONAR in UI.Maui (33), UI (4), Blazor (1+3 sample)
3. NOSONAR in UI.WinUI (17), UI.WPF (10), Sample.WPF
4. NOSONAR in Core, Mvvm, CQRS, Mail, Geography and the remaining singles
5. S2436 bootstrapper pragmas (UI.WinUI, Maui, Blazor, WPF): API redesign, BREAKING
6. Android OnBackPressed CA1422 (code change, user verifies on device)
7. Directory.Build.props NoWarn list + MSTEST0001
8. Unreachable code (BaseBladeService, DictionaryExtensions, EF registration), EuclidianCoordinateBase null projection
9. Push, check CI + Sonar; GitGuardian history rewrite NOT done (force-push needs the user).

## Group 5 design

Rule S2436 allows at most 2 generic parameters on a type and 3 on a method (defaults, not re-checked against the SonarSource page). The six-argument `ConfigureServices` on the four heads is replaced by a fluent chain, every method with at most 2 type parameters, same `[DynamicallyAccessedMembers(PublicConstructors)]` annotations and `RequiresUnreferencedCode` on the scanning overload:
`ConfigureServices<TApplication, TResource>()` (WPF and Blazor: `<TResource>`) registers the shared framework services, then `UseContext<T>()`, `UseCommonServices<T>()`, `UseExceptionHandler<T>()`, `UseSettings<T>()` (one type argument each, same lifetimes), then `RegisterTypes(action[, assembly, filter])` last. `RegisterTypes` holds what ran after the framework registrations before (head framework types or assembly scan, then the callback), so the callback ordering and the scoped/singleton lifetimes stay identical. WPF uses `IHostBuilder.ConfigureServices` callbacks, which run in the order added. No new types were added: only extension methods on the existing static classes.
Rejected: (1) an options/builder object (`new FrameworkBuilder<...>`) still needs a generic type with 5 arguments, or a new type per slot; (2) passing `Type` arguments or a registration lambda (`c => c.Context<T>()`) loses the compile-time constraints and the trimmer's DAM flow; (3) grouping the services in one marker interface (`IFrameworkTypes`) forces every application to declare a new type and moves the problem; (4) keeping the callback in `ConfigureServices` and calling `Use*` after it would run the callback before the `TryAdd` registrations and let an application registration shadow the framework's, a behaviour change.
Trade-off: a head that forgets a `Use*` call fails at resolution time, not at compile time. Documented in CHANGELOG.
