# MAUI: closing the main window while a dialog is open
**Status:** DONE
Started: 2026-12-30

Plan: `.ai/plans/maui-close-with-open-dialog.md`

## Steps
- [x] Add CloseModalPagesAsync with tests
- [x] Close the dialogs from AppWindow.Closing on Windows
- [x] Log instead of showing a message once the main window is gone
- [x] Guard Windows[0] in DialogService
- [x] Changelog and consumer skill
- [x] Compile the Windows target and run the tests

## Notes

- Compiled for `net10.0-windows` and `net11.0-windows` on Linux without errors or warnings. The new tests and the existing modal dialog tests (12) passed on Linux with the linked sources and a stub UI thread.
- `ApplicationClosingTests` runs the cancel, close dialogs, `WM_CLOSE` sequence against a real native window, without native dialog views.
- Run on Windows on 2026-12-30 with `Sample.Maui` and the framework title bar on (MAUI 11.0.10, Windows App SDK 2.5.1, arm64, Debug): `main` crashed in 3 of 3 closes with an open dialog, this fix closed normally in 5 of 5. A dialog that refuses to close kept the window open. The sample returns `null` from `SetTitleBar`, so without a local change it does not show the crash.
- An application's own `AppWindow.Closing` handler runs twice when dialogs were open. It should do nothing when `args.Cancel` is already set.
- Found, not fixed: showing a second dialog while one is open closes both (`Controls.Window.OnNavigatedFrom`).
