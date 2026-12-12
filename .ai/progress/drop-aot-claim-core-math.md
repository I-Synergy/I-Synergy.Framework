# Drop AOT claim from Core and Mathematics
Status: DONE (not moved to .ai/completed: moving would require deleting this file, and deletion was not permitted)
Started: 2026-12-04

## Steps
- [x] 1. Remove IsAotCompatible from Core and Mathematics csproj; keep trim/AOT/single-file analyzers on (explicit EnableSingleFileAnalyzer); Release build before and after; DLL metadata check
- [x] 2. Re-check claimant dependents of Core/Mathematics (no changes to their claims); measure three representative ones
- [x] 3. Sample.WinUI IL2026 suppression removed; trimmed publish in a fresh copy under .ai/tmp/drop-aot-winui-final
- [x] 4a. CHANGELOG (Changed + Fixed under Unreleased)
- [x] 4b. docs/AOT-READINESS-REVIEW.md (Phase 2 status, Sample.WinUI row, section 4 row, dependents note)
- [x] 4c. src/ISynergy.Framework.Core/readme.md (status sentence); Mathematics readme makes no claim, unchanged
- [x] 4d. .ai/session-context.md current-state paragraph (last)

## Notes
- Analyzers: props before/after on Core: EnableTrimAnalyzer=true, EnableAotAnalyzer=true, EnableSingleFileAnalyzer blank before, true after. ILLink.RoslynAnalyzer.dll still passed to csc after the change.
- Release builds: Core 0 warnings before and after; Mathematics 0 before and after; both DLLs (net10.0 and net11.0) had IsAotCompatible and IsTrimmable strings before (1 each) and 0 after.
- Dependents: 16 src libraries claim IsAotCompatible and reference Core. Mvvm, CQRS, AspNetCore Release: 0 warnings, no IL3058. No project in src references Mathematics.
- Sample.WinUI: with the suppressions removed, net11.0 win-x64 trimmed publish reports 0 IL2026 (7 warnings: 5 IL2104 Syncfusion, 1 CS1572 x4 lines). net10.0 publish blocked by NU1605 (package downgrade in Directory.Packages.props, pre-existing, not touched).
- Log files: .ai/tmp/drop-aot-*.log, .ai/tmp/drop-aot-winui-final/publish.log
