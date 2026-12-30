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
- `ApplicationClosingTests` runs the cancel, close dialogs, `WM_CLOSE` sequence against a real native window, without native dialog views. A real app with an open dialog was not closed on Windows yet.
- An application's own `AppWindow.Closing` handler runs twice when dialogs were open. It should do nothing when `args.Cancel` is already set.
- Found, not fixed: showing a second dialog while one is open closes both (`Controls.Window.OnNavigatedFrom`).
