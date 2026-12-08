# Defect fixes
**Status:** DONE
Started: 2026-12-07

## Steps
- [x] Access control
- [x] Event sourcing
- [x] Message bus
- [x] Rest of aspnetcore and observability
- [x] Automations, entity-framework, cqrs
- [x] Mail, key-vault, documents, label printing
- [x] Mvvm, ui, ui-blazor
- [x] Core, calculations

## Notes
- Core, calculations: 41 reproduction tests were written first and failed on the unchanged code (control tests passed). 17 findings are fixed, with CHANGELOG and skill updates. BREAKING: cancellation in NetworkUtility, Distance length mismatch, unknown unit symbol exception type, exact extension and alias matching, DateTimeKind kept on Globalization date helpers. Owner items K1-K14 are in .ai/tmp/defects/owner-decisions.md (batch 7).
- Extra defect found by a test: a one-dimensional NumPy shape written as (n,) was rejected. Fixed.
- Verification: Core 837, IO 127, Globalization 128, Mathematics 994 (1 skipped), Financial 31, Physics 64, UI.Tests 150, UI.Blazor.Tests 31, Sample.Blazor.UI.Tests 36, UI.Maui.Windows.Tests 291 (5 skipped). All 21 examples under tests/skills build with 0 errors; check-consumer-skills passes. Not committed.
