# Default answer in questions
**Status:** DONE
Started: 2027-01-02

## Steps
- [x] `IDialogService.ShowMessageAsync` overload with `defaultResult`, and a check that the answer has a button
- [x] Apply it in the WinUI, WPF and MAUI (Windows) heads
- [x] Tests, readmes, changelog and consumer skill

## Notes

- An overload with a default interface implementation instead of an extra optional parameter: existing compiled callers and own implementations of `IDialogService` keep working.
- MAUI's `DisplayAlertAsync` cannot set a default button. On Windows `DialogService` shows the same `AlertDialog` itself, only when a default is passed. Android, iOS and Mac Catalyst ignore the default.
- Without a default nothing changes: on Windows the first button ("Yes") still has the focus.
- MAUI shows `YesNoCancel` as a single OK button. That was already so and is not changed here.
