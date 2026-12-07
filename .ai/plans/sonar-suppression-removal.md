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
