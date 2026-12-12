# Clear all open SonarCloud issues on PR 183

Status: APPROVED by the user 2026-12-07 ("I want them all gone"). Standing rules: fix at the root, never suppress (no pragma, SuppressMessage, NoWarn, #nullable tricks, exclusions); public API breaks allowed.

## Scope
545 open/confirmed issues on the PR (new code), snapshot in `.ai/tmp/sonar-issues/all.json` (SonarCloud API `issues/search`, pullRequest=183). Re-fetch after each push to see what is left.

## Groups (one agent at a time, no parallel builds)
1. A: `src/` issues (S3776 complexity, S4136 overload adjacency, CA1859, CS0618 x3 OpenBao, CA2263, IL2026 Documents.Syncfusion, S2436, S3928, S4456, S8969, S3267, CA2208, CsWinRT1028 in UI.Maui)
2. B: `scripts/` PowerShell (S8677 x24, S3776 x3)
3. C: MSTest/CA/compiler/analyzer findings in tests (MSTEST0037/0068/0084/0049/0046, CA1861, CA2263, CA1859, CA1869, CA1836, CA1069, CS0649, S2699 x5 BLOCKER, S2701, S4136, S1104, S110, S3265, TrimSmokeTests items)
4. D: IL2026/IL3050/IL2075 in tests (~190): use source-generated JsonTypeInfo overloads or annotate with RequiresUnreferencedCode/RequiresDynamicCode at the right level; no pragma
5. E: CsWinRT1028/1030/1032 (WinRT AOT partial/class requirements) in UI.WinUI.Tests, UI.Maui.Windows.Tests, TrimSmokeTests projects and src/UI.Maui
6. Push, wait for the PR build, re-fetch issues, repeat for what is left (new issues introduced by the fixes included).

## Checks per group
Build and run the affected projects in Release (`MSBUILDDISABLENODEREUSE=1`, `-nodeReuse:false -maxcpucount:1`), 0 new warnings, tests green, CHANGELOG entries only for behaviour/public API changes.

## Added 2026-12-07 (user: "pak de bestaande pragma's ook aan")
Existing suppressions in the repo must be fixed too, without replacing them by other suppressions:
- Group F: `#pragma warning disable`, `[SuppressMessage]`, `NoWarn` in `src/` and `samples/` (S2436 on the public bootstrapper overloads in UI.WinUI/UI.Maui/UI.Blazor/UI.WPF; S3776 in Core BaseCollectionExtensions, ArrayExtensions, DictionaryExtensions, ExceptionExtensions, RedBlackTree; S2436 in Core WeakEventListener; S1133 on obsolete members in Core FileResult and KeyVaultOptions; S1244 in Core Point/NumericRange; S101 in UI.WPF ClipboardService; CS0618 in UI.WinUI WindowsAppSdkHostBuilder; CA1823 in Mathematics MatArrayFlags; S2325 in Sample.Monitor.SignalR; CA1422 in TrimSmokeTests MacCatalyst AppDelegate).
- Group G: remaining pragmas in `tests/` after groups C, D, E (CS0618 in Mathematics.Tests, SYSLIB1045 in Sample.Blazor.UI.Tests, CA1861, CA1859, CS8600/CS8625, CS8618, CS4014, CS1574, SYSLIB0050, IL2026/IL3050 parity tests, CsWinRT1030).
- Not touchable: Reqnroll generated `*.feature.cs` files (`#pragma warning disable` is generated). They are excluded from Sonar by the generator marker; verify, do not edit.
- Decision needed from the user where a fix requires an API redesign (S2436 bootstrappers: 5-6 type arguments).
