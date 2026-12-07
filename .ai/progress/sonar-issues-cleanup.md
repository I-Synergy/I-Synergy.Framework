# Clear all open SonarCloud issues on PR 183
Status: IN PROGRESS
Started: 2026-12-07
Plan: `.ai/plans/sonar-issues-cleanup.md`

## Steps
- [x] Group A: src issues
- [x] Group B: scripts
- [ ] Group C: test analyzer findings
- [ ] Group D: IL2026/IL3050 in tests
- [ ] Group E: CsWinRT findings
- [ ] Push, re-fetch Sonar issues, fix what is left

## Notes
- Group A (src): all 22 src findings addressed. S4136 reordered (AspNetCore Json/Result, Core EnumExtensions, UI.WinUI SettingsStorage). EnumUtility.GetValues split (eager argument check, private iterator), `!` removed. IL2026 propagated: RequiresUnreferencedCode on IDocumentService.GenerateExcelSheetAsync and DocumentService (CHANGELOG Changed, BREAKING). EventSourcing ScanEventTypes split + Where. CA1859 concrete Dictionary. CS0618: KeyVaultOptions.Token now forwards to internal LegacyToken (InternalsVisibleTo OpenBao); OpenBao provider and binder use LegacyToken; provider pragma removed; config key is a literal (nameof would reference the obsolete member). CA2263 generic GetTypeInfo<T> gated by NET11_0_OR_GREATER (only exists on net11). S2436 Blazor AddFrameworkServices reduced to 3 generics (exception handler and resource registration moved into public overloads). S2436 MAUI PreferencesSettingsService drops TRoamingSettings (CreateRoamingSettings virtual, NotStoredRoamingSettings default); sample, tests, readme, CHANGELOG Unreleased updated. CsWinRT1028 partial (net11-windows build clean). S3928/CA2208 EnumCollection throws InvalidOperationException (CHANGELOG Fixed). S3776 ResourceUtility and BaseBladeService split into helpers.
- Open: public Blazor ConfigureServices overloads keep their pre-existing `#pragma warning disable S2436` (5 type arguments); Sample.Syncfusion Program.cs:26 raises IL2026 (entry point cannot carry RequiresUnreferencedCode, IL2123).
- Group B (scripts/Invoke-TrimSmoke.ps1 only; Invoke-AotApiSmoke.ps1 has no open findings): all 24 S8677 and 3 S3776 addressed, no suppression.
  - S8677: every Write-Host now sits in a Show- helper (Show-Line, Show-Step, Show-Expectation, Show-PublishCommand, Show-LaunchLine). Rule-renaming was not used for functions that return data (Invoke-Publish returns the exit code, Invoke-SmokeSeries/Invoke-Head/Invoke-AotHead return objects, Invoke-SelfTest returns the failure count). Write-Output was rejected for those because it would pollute the captured return values. Nested Expect prints through Show-Expectation.
  - S3776 Get-SmokeVerdict (19): split into Get-ExitCodeReasons, Get-ResultFileVerdict, Get-ScenarioSummaryVerdict.
  - S3776 Invoke-SmokeSeries (18): per-launch print moved to Show-LaunchLine; the run step shared as Invoke-SeriesStep.
  - S3776 Invoke-Head (31): split into New-HeadContext, Invoke-WarningStep (shared with the AOT path, ILLink/ILC tag), Invoke-SeriesStep, Invoke-ControlStep; trimmed publish and proof stay inline.
  - No function or parameter renamed; no callers, ci.yml or docs changed. Line endings CRLF kept.
  - Verification: parse 0 errors; -SelfTest and -AssessLog output byte-identical to the untouched script; behaviour harness (.ai/tmp/groupB/harness.ps1) loads both versions' functions via AST with publish, app launch, stale-cache delete and AOT copy mocked: 16 scenarios across Invoke-Head, Invoke-AotHead and Invoke-SmokeSeries plus 468 Get-SmokeVerdict cases, outputs identical (host text, returned objects, object counts = 1 each). AST check: Write-Host only inside Show- functions and at script level.
  - Not verified: PSScriptAnalyzer and the Sonar rerun (module not installed); the real CI trim/AOT run (not executed by design).
