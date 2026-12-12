# Fix view model dispose ordering

**Status:** DONE
Started: 2026-12-04

## Steps
- [x] Root cause established (which framework code disposes the view model before the view's bindings are detached; check all heads that share the pattern: MAUI, WinUI, WPF, Blazor, and the navigation/blade services)
- [x] A test that fails before the fix and passes after
- [x] Fix in the framework (correct the ordering, e.g. detach BindingContext/DataContext before disposing; no swallowing, no suppressions)
- [x] Verify in the running Sample.Maui (diagnostic log: no ObjectDisposedException, 9 pages OK), untrimmed with -p:PublishReadyToRun=false and fully trimmed
- [x] Affected test projects pass; CHANGELOG entry ([BREAKING] with migration if a public contract changes)
- [x] Regression from the detach fix: a view load still pending when its view is detached (WinUI `ViewModel = null`) made `InitializeViewAndViewModel` throw `NullReferenceException` (UNOBSERVED) on the trimmed WinUI sample. Fixed in `BaseNavigationService.InitializeViewAndViewModel` (capture the view model, per-navigation generation, skip init and notify when the view was detached, rebound or disposed). Test `GoBackAsync_LoadPendingOnDetachedView_DoesNotInitializeOrThrow` fails with NRE before the fix, passes after. WinUI walk opens each page twice; trimmed WinUI: 18/18 OK, 0 NRE, 0 UNOBSERVED, 0 COM. Maui untrimmed and trimmed walks re-run: 18/18 OK, 0 errors. Tests re-run: UI 127, WPF 85, MAUI Windows 200 (5 skipped), WinUI arm64 193 (9 skipped).
- [x] Review finding: the global per-navigation generation let an unrelated view load (for example a modal) cancel a displayed frame page's pending initialization. Test `InitializeViewAndViewModel_UnrelatedViewLoadedMeanwhile_StillInitializesDisplayedPage` fails with the generation (InitializeCalls 0), passes after. Now a per-view ticket (`ConditionalWeakTable<IView, object>`) supersedes only an earlier load of the same view; the detach, rebound and disposed checks are unchanged. Re-run: UI 128/128, WPF 85, MAUI Windows 200 (5 skipped), WinUI arm64 193 (9 skipped), trimmed WinUI walk 18/18 OK with 0 NRE/UNOBSERVED/COM (2 caught load-wait TimeoutExceptions), trimmed Maui walk 18/18 OK with 0 errors. Output folders `.ai/tmp/spikes/fix3-winui-trim`, `fix3-maui-trim`.

## Notes
- Symptom: first-chance `ObjectDisposedException` for `Sample.ViewModels.MauiControlsViewModel` from `ObservableClass.SetValueCore` (`ThrowIfDisposed`) via `TypedBinding.ApplyCore`, during page teardown. Logged in `.ai/tmp/spikes/diag-maui-r4.log` and `diag-maui-untrimmed-r5.log`.
- Fix: base hook `protected virtual void DetachFrameView(IView)` (default no-op, additive, not [BREAKING]) in `src/ISynergy.Framework.UI/Services/Base/BaseNavigationService.cs`, called by `DetachDisplayedView()` before the back-navigation frame dispose. Overrides: MAUI (`BindingContext = null`), WinUI (`ViewModel = null`), WPF (`DataContext = null`; WPF `ViewModel = null` throws on `value.Title`). MAUI `NavigationService` modal `GoBackAsync` and shutdown `Dispose` detach before scope dispose.
- Test: `tests/ISynergy.Framework.UI.Tests/Services/Base/BaseNavigationServiceTests.cs`. Red before the base call (`SecondNavigationViewModel disposed, bound=True`), green after. Round-trip test checks the restored view is bound again (reopen).
- Blade: `BaseBladeService.RemoveBlade` already detaches before removal (`DetachBladeView`); no change needed.
- Dialog: MAUI `DialogService` Closed handler disposed the scope synchronously before the async modal pop; now `DetachDialogWindow(dialog)` clears the window's binding context first. `WireDialogHandlers` gained a nullable `Window?` parameter (tests pass null).
- Sample: the walk now opens each page twice (18 openings). Found a pre-existing `SlideShowViewModel` NRE (timer fired every 5 s after close, because base Dispose cleared the timer property first); fixed by stopping timers before `base.Dispose`.
- Verified: untrimmed (`-p:PublishReadyToRun=false`) and trimmed diagnostic walks: 18/18 PAGE OK, 0 ObjectDisposedException, 0 NullReferenceException (logs `.ai/tmp/spikes/diag-fix-untrim2.log`, `diag-fix-trim.log`).
- Tests: UI.Tests 126/126; UI.WPF.Tests 85/85; UI.Maui.Windows.Tests 200 passed, 5 skipped; UI.WinUI.Tests (arm64) 193 passed, 9 skipped.
- Sample.WinUI trimmed walk now run (see the regression step below): 18/18 OK, 0 NRE, 0 UNOBSERVED.
- Remaining observation (not changed): `BaseBladeService.AddBladeToOwner` runs after the blade load wait and adds the view without re-checking that the blade is still open; a blade closed during its load would be re-added. Same class as the navigation fix, separate code path.
