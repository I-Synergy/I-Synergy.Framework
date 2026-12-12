# Fix blade re-added when closed during its load
**Status:** DONE
Started: 2026-12-04

## Steps
- [x] Root cause confirmed; all paths checked (BaseBladeService and the WinUI, WPF, MAUI BladeService overrides; also initialization of the blade's view model after the wait, since a closed/detached/disposed blade view model must not be initialized, notified or re-added; reopening the same singleton blade while a previous load is pending)
- [x] Tests that fail with the current code and pass after (closed during load; closed then reopened during load; an unrelated blade loading meanwhile must not be affected)
- [x] Fix in the framework, guard scoped to the affected blade instance/owner; no suppressions; avoid changing public or protected signatures unless really needed (allowed, then [BREAKING] with migration)
- [x] Sample walk: extend the diagnostic walk to open a blade and close it immediately, then reopen it; verify trimmed Sample.WinUI and Sample.Maui (new output folders, 0 NRE/ODE/UNOBSERVED, no stray blade left open)
- [x] UI, WPF, MAUI Windows and WinUI test projects pass; CHANGELOG Fixed entry

## Notes
- Root cause: SetupAndOpenBladeAsync awaited the view load and then added the view unconditionally, so a blade closed during the load (its Closed ran before the owner had it, and before the scope-release handler existed) stayed open and its scope leaked. The view model was also initialized and notified after the close.
- Fix: each open tracks its own closed state and each view its latest open ticket; the view is initialized and shown only while that open is current (same view, not closed, still bound, not disposed). A blade closed while opening is released by OpenBladeInternalAsync and its close reported once. Unrelated blades are not affected (test SetupAndOpenBladeAsync_UnrelatedBladeLoadingMeanwhile_StillShowsItsBlade is green before and after).
- Red before the fix: OpenBladeAsync_WhenClosedDuringLoad_IsNotAddedToOwnerOrInitialized and OpenBladeAsync_WhenClosedThenReopenedDuringLoad_ShowsOnlyTheReopenedBlade fail on the pre-fix flow (checked by reverting the base flow in a copy).
- Walks: trimmed Sample.WinUI (`.ai/tmp/spikes/diag-fix4-winui-trim.log`) and trimmed Sample.Maui (`.ai/tmp/spikes/diag-fix5-maui-trim.log`): closed-during-load leaves 0 blades (0 modal pages on MAUI), reopened shows 1, after close 0; 0 NRE, 0 UNOBSERVED, 0 ODE, 0 COM; TimeoutException entries are caught load waits.
