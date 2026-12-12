# Native AOT for samples, tools and tests
Status: IN PROGRESS (scope narrowed 2026-12-06 to MAUI and ASP.NET; console samples, other samples and Phase 3 deferred)
Started: 2026-12-05
Plan: `.ai/plans/aot-samples-and-tests.md` (approved)

## Steps
- [x] Phase 1: library compatibility app with TrimmerRootAssembly for every library claiming IsAotCompatible
- [x] Phase 1: UI heads rooted the same way (N/A: no head claims IsAotCompatible; see Notes)
- [x] Phase 1: CI job (written; not run on GitHub)
- [ ] Phase 2: Sample.WinUI and Sample.Maui (Windows)
- [ ] Phase 2: console samples
- [ ] Phase 2: assess Sample.Monitor.SignalR, Sample.Automation, tools/NugetUnlister, API samples
- [ ] Phase 2: record which samples cannot be AOT, with the reason
- [ ] Phase 3: Mathematics.Tests under Native AOT (pilot) and compare with the JIT run
- [ ] Phase 3: decide with the user whether to extend
- [ ] Docs and session context

## Notes
- Phase 1 (2026-12-05): 39 src libraries evaluated IsAotCompatible=true at Phase 1 (`dotnet msbuild -getProperty`); 8 did not: EntityFramework, EventSourcing.EntityFramework, EventSourcing.Storage (EF Core), Mail.SendGrid, Documents.Syncfusion (vendor SDK), UI.WinUI, UI.Maui (IsTrimmable only), UI.WPF (cannot trim). Heads are not claimed, so no head rooting app was added; WinUI and MAUI Windows Native AOT smoke apps already exist.
- App: tests/ISynergy.Framework.AotCompatibility (readme.md has commands, gate, claim verdicts). Publish: 186 IL warnings, 0 ours after one fix (Physics EnumExtensions.GetSymbol: GetMember/All to GetField/PublicFields; Physics tests 62/62). Dependencies: ASP.NET Core 157 MVC via annotated opt-in + 2 SignalR + 2 Components; DYMO.Connect.SDK 17; VaultSharp 8. Exit 0.
- Claims that do not hold for non-annotated APIs: AspNetCore.Monitoring, Printer.Label.Dymo, KeyVault.OpenBao, UI.Blazor. AspNetCore holds only while the annotated MVC opt-in is not called. Claims left in place at Phase 1, then withdrawn on 2026-12-05 for all four (property removed from the four projects; references and roots removed from the app; app readme, review doc, CHANGELOG and session context updated). Re-verified: 35 claims; `IsAotCompatible` evaluates empty for the four and `true` for AspNetCore; publish exit 0 with 157 IL warnings, 0 from our code (all ASP.NET Core MVC); binary exits 0. Nothing in src/ references the four.
- Sample.Api (2026-12-05): controllers converted to minimal API endpoints; `AddControllerWithDefaultJsonSerialization` removed; `ConfigureDefaultJsonSerialization(SampleJsonContext.Default)` used. Re-published the compatibility app: 0 IL warnings in total (the 157 MVC warnings are gone), exit 0, binary exits 0. The AspNetCore caveat no longer applies. Sample.Api itself is not an AOT app in this phase.
- Phase 2 (2026-12-05, Sample.WinUI and Sample.Maui, Windows x64, Native AOT): Sample.Maui 10/10 launches pass (58 of 60 IL warnings from our generated XAML, InitializeComponentRuntime fallback, not fixed). Sample.WinUI 0/10: the page walk stops at the Syncfusion chart page (third-party FunnelPlotArea binding, AOT only; the untrimmed JIT control passes 3/3). Fixed: `UI.WinUI` LoadingView string binding (framework), DevFlow agent Debug-only in Sample.Maui, CS1572/CS1573/NETSDK1198 in the samples. Not fixed: 150 string-path bindings (WMC1510) in Sample.WinUI XAML. Step not ticked: the Sample.WinUI step is not done.
- Follow-up (2026-12-05): Syncfusion key registration added to both samples (env SYNCFUSION_LICENSE_KEY, process scope; not verified with a key). Both samples build in Debug with 0 warnings. UI.WinUI arm64 tests 193 passed, 9 skipped, 0 failed (LoadingView: no unit test, the type needs Application.Services and a live window). Smoke apps have no MAUI XAML source generation (0 .sg.cs files), so their clean result does not cover the 58 XAML fallback warnings. The fix of the 150 WinUI bindings and the 58 MAUI warnings is NOT done in this session; see the session handoff.
