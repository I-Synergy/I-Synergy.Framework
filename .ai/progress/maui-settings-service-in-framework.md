# MAUI settings service in ISynergy.Framework.UI.Maui
**Status:** DONE
Started: 2026-12-04

## Steps
- [x] Tests first: round-trip, old representation, app-supplied context, missing metadata, corrupt value (tests/ISynergy.Framework.UI.Maui.Windows.Tests/Settings)
- [x] Trim smoke round-trip scenario (tests/ISynergy.Framework.UI.Maui.TrimSmokeTests/Scenarios) and catalog entry
- [x] Implement PreferencesSettingsService<TLocal,TGlobal,TRoaming> and internal framework JSON context in ISynergy.Framework.UI.Maui
- [x] MAUI Windows tests green for PreferencesSettingsServiceTests (13/13) and the shared smoke scenarios on the JIT (not yet full suite)
- [x] UI tests green (ISynergy.Framework.UI.Tests)
- [x] Refactor samples/Sample.Maui SettingsService to derive; delete Serialization/SettingsJsonContext.cs
- [x] Update UI.Maui readme (usage), CHANGELOG (Unreleased), scenario counts in docs/AOT-READINESS-REVIEW.md and trim smoke readme
- [x] scripts/Invoke-TrimSmoke.ps1 -Head Maui passes
- [x] Trimmed publish of Sample.Maui into .ai/tmp/spikes/ (new folder), 18/18 pages OK, no settings exceptions
- [x] Status set to DONE, file left in place

## Notes
- Reused (no duplicates): ISettingsService, ILocalSettings, IRoamingSettings, IGlobalSettings, IReloadable, IMessengerService, IPreferences (already registered by UI.Maui MauiAppBuilderExtensions as Preferences.Default), ReflectionExtensions.GetPropertyValue (DAM-annotated), Themes (Core enum, value 0/1/2), JsonSerializerContext.GetTypeInfo(Type).
- Not reused: ObservableClassExtensions.GetProperties (its IL2075 suppression would let trimmed settings properties vanish silently); own DAM-annotated enumeration with the same write filter.
- Sample.Shared LocalSettings persists public read-write properties only; IsLightThemeEnabled (get-only) is never stored.
- Verified: MAUI Windows tests 213 passed / 5 skipped (0 failed); UI.Tests 131/131; Invoke-TrimSmoke -Head Maui PASS (trimmed 39/39, control 39/39, ILLink ours 0).
- Verified: trimmed Sample.Maui publish (.ai/tmp/spikes/sample-maui-trimmed-settings) exit 0, 0 ILLink warnings attributed to settings or UI base; run log .ai/tmp/spikes/sample-maui-trimmed-settings-run.log: 18/18 PAGE OK, 0 failures, no settings exception.
- Unverified: Android, iOS, Mac Catalyst; real device MAUI Preferences store with pre-change data (compat verified on representation via the in-memory store only); WinUI/WPF/Blazor out of scope.
