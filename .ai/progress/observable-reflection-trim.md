# Observable model reflection and trimming
Status: IN PROGRESS
Started: 2026-12-04

Source of decisions: `.ai/plans/observable-reflection-trim.md` (Council Record, Decision items 1-6, user decision: by reference)

## Steps
- [x] Audit: list every src/samples/tests/templates place relying on old value equality (recorded in Notes)
- [x] Core: IObservableClass DAM annotation; Validate uses IsAssignableFrom + runtime-type [Identity]; suppressions removed
- [x] Core: ObservableClass Equals/GetHashCode (identity-or-reference, runtime type); explicit value comparison method
- [x] Core: SetValueCore and Property.Set change detection for IObservableClass values by reference
- [x] Core: GetProperties takes IObservableClass; CompareUtility keeps value compare for nested models; BaseCollectionExtensions / ViewModelExtensions / Blazor View need no change
- [x] Core Release build with analyzers: 0 IL2075 (0 warnings, full rebuild)
- [x] Tests (Core): ObservableIdentityEqualityTests, ObservableNestedValidationTests added; ObservableClassTests no-identity case updated; Core 710/710 pass
- [x] Tests: Mvvm 309 (+2 skipped), UI 131, UI.WinUI arm64 193 (+9 skipped), UI.Maui.Windows 213 (+5 skipped), UI.WPF 85 pass
- [x] Smoke apps (WinUI, MAUI): SmokeIdentityModel, SmokeIdentityHolder, SmokeNestedChildModel, SmokeNestedParentModel, ObservableModelScenarios added to Scenarios/Doubles and SmokeCatalog
- [x] Build + test: Automations 37 (+4 skipped), Mathematics 965 (+1 skipped), AspNetCore 19, EntityFramework 49 (+9 skipped) pass; Sample.Blazor.UI.Tests builds (Playwright run not done)
- [x] Native AOT publish + smoke run: WinUI (-c Release -r win-x64) 35/35 exit 0 (.ai/tmp/aot-obs-winui-a); MAUI (-c Release -f net11.0-windows10.0.26100.0) 49/49 exit 0 (.ai/tmp/aot-obs-maui-a); no IL2112/IL2113; MAUI-only IL2070 in MauiItemsView.DragDrop (pre-existing)
- [x] Docs: CHANGELOG ([BREAKING] + migration), Core readme, docs/libraries ObservableClass and IObservableClass pages, docs/AOT-READINESS-REVIEW.md, .ai/session-context.md current-state paragraph

**Status:** DONE (not moved to .ai/completed; the file move needs the main conversation, and nothing is deleted)

## Notes
- Audit (equality-dependent code): Core `ObservableRangeCollection.RemoveRange`, `CollectionExtensions.SynchronizeCollection` (no callers in repo), `Property<T>.Set`, `ObservableClass.SetValueCore` (fixed to reference for observables), `TreeNode` Children Contains/Remove (now reference, previously structural), `BaseBladeService` Blades.Remove (reference), `CompareUtility.CompareObject` (kept value compare for nested observables). Mvvm selection, ViewModelExtensions, UI.Blazor View, BaseCollectionExtensions: no reliance on model equality; no change. Samples/templates: no reliance found.
- Test updates: ObservableClassTests.TestIfProductsWithoutIdentityAreEqual renamed and inverted (reference equality).
- Behaviour note: ViewModel derives from ObservableValidatedClass, so view models without identity now compare by reference (were structural).
- Scratch file left behind: .ai/tmp/observable-CHANGELOG-new-a.md (a delete was denied; not retried).
- Stray background python3 call (no python on PATH) was left running after a 120 s timeout; it does no work on the repository.

## Notes
